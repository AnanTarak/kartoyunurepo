using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PatatesJoe.Data;
using UnityEngine;
using UnityEngine.TestTools;

namespace PatatesJoe.Core.Tests
{
    /// <summary>Text tables: reading, falling back, filling in, joining and the check.</summary>
    public sealed class LocTests
    {
        [TearDown]
        public void BackToTheRealTables() => Loc.Reset();

        static string[] Row(string csv) => LocTable.Rows(csv).Single().ToArray();

        // ---- Reading ----

        [TestCase("a,b,c", new[] { "a", "b", "c" })]
        [TestCase("a,,", new[] { "a", "", "" }, Description = "empty fields at the end")]
        [TestCase("a,\"1,5\",c", new[] { "a", "1,5", "c" })]
        [TestCase("a,\"he said \"\"hi\"\"\",c", new[] { "a", "he said \"hi\"", "c" })]
        [TestCase("a,\"\"\"\"\"\",c", new[] { "a", "\"\"", "c" })]
        [TestCase("a,\"\",c", new[] { "a", "", "c" })]
        [TestCase("a,5\" boy,c", new[] { "a", "5\" boy", "c" }, Description = "quote inside a plain field")]
        [TestCase("a,\"two\nlines\",c", new[] { "a", "two\nlines", "c" })]
        [TestCase("a,\"two\r\nlines\",c\r\n", new[] { "a", "two\nlines", "c" })]
        [TestCase("\uFEFFa,b", new[] { "a", "b" }, Description = "byte order mark of a spreadsheet")]
        [TestCase("a, b ,ığüşöçİ", new[] { "a", " b ", "ığüşöçİ" })]
        public void FieldsAreReadAsWritten(string csv, string[] expected) => CollectionAssert.AreEqual(expected, Row(csv));

        [TestCase("a,b\n\n\nc,d\n")]
        [TestCase("a,b\r\nc,d")]
        [TestCase("a,b\rc,d\r")]
        public void EmptyLinesAndEveryLineEndAreFine(string csv)
        {
            var rows = LocTable.Rows(csv);
            Assert.AreEqual(2, rows.Count);
            CollectionAssert.AreEqual(new[] { "c", "d" }, rows[1]);
        }

        [Test]
        public void NothingHasNoRows()
        {
            Assert.IsEmpty(LocTable.Rows(""));
            Assert.IsEmpty(LocTable.Rows(null));
        }

        [Test]
        public void WrittenRowsAreReadBackTheSame()
        {
            var rows = new[] { new[] { "key", "tr", "en" }, new[] { "a", "bir, \"iki\"\nüç", " space " }, new[] { "b", "", "\"" }, new[] { "", "", "" } };
            var again = LocTable.Rows(LocTable.Write(rows));
            Assert.AreEqual(rows.Length, again.Count);
            for (int i = 0; i < rows.Length; i++) CollectionAssert.AreEqual(rows[i], again[i]);
        }

        // ---- Texts ----

        const string Sample = "key,tr,en\nboth,iki,two\nonly_tr,bir,\nonly_en,,one\ncount,{0} kart,{0} cards\n";

        [Test]
        public void TextFollowsTheLanguageAndFallsBack()
        {
            Loc.Use(("t", Sample));
            Assert.AreEqual("iki", Loc.T("both"));
            Assert.AreEqual("one", Loc.T("only_en"), "nothing in Turkish, so English");
            int changes = 0;
            Loc.LanguageChanged += () => changes++;
            Loc.Language = "en";
            Loc.Language = "en";
            Assert.AreEqual(1, changes);
            Assert.AreEqual("two", Loc.T("both"));
            Assert.AreEqual("bir", Loc.T("only_tr"));
            Loc.Language = "de";
            Assert.AreEqual("iki", Loc.T("both"), "unknown language");
            Assert.IsTrue(Loc.Has("only_en"));
            Assert.IsFalse(Loc.Has("nothing"));
            Assert.IsFalse(Loc.Has(null));
        }

        [Test]
        public void UnknownKeyShowsItselfAndIsReportedOnce()
        {
            Loc.Use(("t", Sample));
            LogAssert.Expect(LogType.Warning, new Regex("nope"));
            Assert.AreEqual("[nope]", Loc.T("nope"));
            Assert.AreEqual("[nope]", Loc.T("nope", 1));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void KeyThatComesTwiceKeepsItsFirstTextInTheOrderOfTheFiles()
        {
            LogAssert.Expect(LogType.Warning, new Regex("'a'.*twice.*z_file"));
            Loc.Use(("z_file", "key,tr,en\na,sonra,later\n"), ("a_file", "key,tr,en\na,önce,first\n"));
            Assert.AreEqual("önce", Loc.T("a"));
        }

        [Test]
        public void ValuesAreFilledIn()
        {
            Loc.Use(("t", "key,tr,en\none,{0} kart,{0} cards\nswap,{1} / {0},{0} / {1}\nnumber,{0:0.0},{0:0.0}\nplain,%{x},%{x}\n"));
            Assert.AreEqual("3 kart", Loc.T("one", 3));
            Assert.AreEqual("b / a", Loc.T("swap", "a", "b"));
            Assert.AreEqual("1,5", Loc.T("number", 1.5f), "a comma in Turkish, whatever the computer speaks");
            Loc.Language = "en";
            Assert.AreEqual("1.5", Loc.T("number", 1.5f));
            Assert.AreEqual("%{x}", Loc.T("plain"));
            Assert.AreEqual("{0} cards", Loc.T("one"), "no values, no filling in");
            Assert.AreEqual("{0} cards", Loc.T("one", null));
            Assert.AreEqual(" cards", Loc.T("one", new object[] { null }));
            Assert.AreEqual("3 cards", Loc.T("one", 3, 4), "one too many is ignored");
        }

        [Test]
        public void WrongValuesNeverThrow()
        {
            Loc.Use(("t", "key,tr,en\nfew,{0} ve {1},x\nbroken,{0} ve {,x\nformat,{0:Q9},x\n"));
            LogAssert.Expect(LogType.Warning, new Regex("few"));
            LogAssert.Expect(LogType.Warning, new Regex("broken"));
            LogAssert.Expect(LogType.Warning, new Regex("format"));
            Assert.AreEqual("a ve {1}", Loc.T("few", "a"));
            Assert.AreEqual("a ve {", Loc.T("broken", "a"));
            Assert.AreEqual("5", Loc.T("format", 5));
        }

        // ---- Joining ----

        [Test]
        public void JoinedTableIsSortedAndLosesNothing()
        {
            const string a = "key,tr,en\nz.last,\"son, \"\"en son\"\"\",last\nb,iki\nsame,x,y\n", b = "key,en,tr,de\na.b,first,ilk,erste\nsame,y,x,\nb,two,,\n";
            string joined = LocTable.Merge(new[] { ("a", a), ("b", b) });
            var rows = LocTable.Rows(joined);
            CollectionAssert.AreEqual(new[] { "key", "tr", "en", "de" }, rows[0]);
            CollectionAssert.AreEqual(new[] { "a.b", "b", "same", "z.last" }, rows.Skip(1).Select(r => r[0]));
            CollectionAssert.AreEqual(new[] { "a.b", "ilk", "first", "erste" }, rows[1]);
            CollectionAssert.AreEqual(new[] { "b", "iki", "two", "" }, rows[2]);
            CollectionAssert.AreEqual(new[] { "z.last", "son, \"en son\"", "last", "" }, rows[4]);
            Assert.AreEqual(joined, LocTable.Merge(new[] { ("joined", joined) }), "joining again changes nothing");
        }

        [TestCase("key,tr,en\nk,başka,same\n", "\"bir\" in a and \"başka\" in b")]
        [TestCase("key,tr,en\nn,bir, iki,two\n", "'n' has more fields")]
        [TestCase("key,tr,en\nn,\"bir,two\n", "never closed")]
        [TestCase("tr,en\nbir,one\n", "first line")]
        [TestCase("key,tr,en\n,bir,one\n", "without a key")]
        public void WhatWouldGetLostIsRefused(string second, string reason)
        {
            var error = Assert.Throws<InvalidOperationException>(() => LocTable.Merge(new[] { ("a", "key,tr,en\nk,bir,same\n"), ("b", second) }));
            StringAssert.Contains(reason, error.Message);
        }

        // ---- Check ----

        static LocTable.Result Check(string csv, params string[] used)
        {
            var usage = new LocTable.Usage();
            foreach (string key in used) usage.Keys[key] = "Some.cs";
            return LocTable.Check(new[] { ("t.csv", csv) }, usage, "tr", "en");
        }

        [TestCase("key,tr,en\na,bir,one\n", null)]
        [TestCase("key,tr,en\na,{0} {1:0},{1} {0}\n", null, Description = "order and format are free")]
        [TestCase("key,tr,en\na,bir,\n", "no text in en")]
        [TestCase("key,tr,en\na,,one\n", "no text in tr")]
        [TestCase("key,tr,en\na,bir,one\na,bir,one\n", "twice")]
        [TestCase("key,tr,en\na,{0},one\n", "{0} in tr but no {n} in en")]
        [TestCase("key,tr,en\na,{0} {1},{0}\n", "{0} {1} in tr but {0} in en")]
        [TestCase("key,tr,en\na,{1},{1}\n", "leaves out a number")]
        [TestCase("key,tr,en\na,{0} {,{0}\n", "broken braces in tr")]
        [TestCase("key,tr,en\na,\"{0\",\"{0\"\n", "broken braces")]
        [TestCase("key,tr,en\na,bir, iki,one\n", "4 fields instead of 3")]
        [TestCase("key,tr,en\na,\"bir,one\n", "never closed")]
        [TestCase("key,tr\na,bir\n", "first line")]
        [TestCase("", "first line")]
        [TestCase("key,tr,en\nb,bir,one\n", "'a' is in no table, used in Some.cs")]
        public void CheckFindsWhatIsWrong(string csv, string error)
        {
            var errors = Check(csv, "a").Errors;
            if (error == null) Assert.IsEmpty(errors);
            else Assert.IsTrue(errors.Any(e => e.Contains(error)), string.Join("\n", errors));
        }

        [Test]
        public void UnusedKeyIsOnlyAWarningAndComposedKeysAreKnown()
        {
            var usage = new LocTable.Usage();
            usage.Prefixes.Add("slot.");
            usage.Mentions["from.asset"] = "A.asset";
            var result = LocTable.Check(new[] { ("t", "key,tr,en\nslot.1,a,a\nfrom.asset,b,b\nold,c,c\n") }, usage, "tr", "en");
            Assert.IsEmpty(result.Errors);
            StringAssert.Contains("'old' is never used", result.Warnings.Single());
            Assert.AreEqual(3, result.Keys);
        }

        [Test]
        public void MissingKeyIsFoundAlsoWhereItOnlyLooksLikeOne()
        {
            var usage = new LocTable.Usage();
            foreach (string text in new[] { "hub.titel", "hub.title", "other.thing", "hub", "Hello hub." }) usage.Mentions[text] = "Some.cs";
            usage.Prefixes.Add("hub.page_");
            usage.Prefixes.Add("hub.ti");
            usage.Prefixes.Add("file.");
            var errors = LocTable.Check(new[] { ("t", "key,tr,en\nhub.title,a,a\n") }, usage, "tr", "en").Errors;
            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("'hub.titel' looks like a key", errors[0]);
            StringAssert.Contains("'hub.page_'", errors[1]);
        }

        // The editor assembly is not among the references of the tests, so its check is called by name.
        static object Editor(string method, params object[] args) => Type.GetType("PatatesJoe.EditorTools.LocCheck, PatatesJoe.Editor", true)
            .GetMethod(method, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, args);

        [Test]
        public void KeysAreFoundInCode()
        {
            var usage = new LocTable.Usage();
            Editor("ReadCode", "A.cs", @"
                // Loc.T(""in.comment"")
                x = Loc.T(""plain""); y = Loc.T(""with.args"", 1); z = Loc.T(""added."" + n); w = Loc.T($""filled.{n}.end"");
                v = Loc.T(yes ? ""if.yes"" : ""if.no""); Say(""line_"", ""talk.visit_"" + i);", usage);
            Editor("ReadCode", "Assets/Scripts/Editor/B.cs", @"Set((""passive.type"", type));", usage);
            CollectionAssert.AreEquivalent(new[] { "plain", "with.args" }, usage.Keys.Keys);
            CollectionAssert.IsSubsetOf(new[] { "added.", "filled.", "talk.visit_" }, usage.Prefixes.ToArray());
            CollectionAssert.IsSubsetOf(new[] { "if.yes", "if.no" }, usage.Mentions.Keys.ToArray());
            Assert.IsFalse(usage.Mentions.ContainsKey("passive.type"), "a field of a card");
        }

        [Test]
        public void KeysAreFoundInScenesAndAssets()
        {
            const string yaml = "%YAML 1.1\n--- !u!114 &1\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: abc, type: 3}\n  key: hub.title\n"
                + "--- !u!114 &2\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: other, type: 3}\n  key: not.a.text\n  lines:\n  - text: dialogue.first\n  - dialogue.second\n";
            var usage = new LocTable.Usage();
            Editor("ReadAsset", "A.unity", yaml, new[] { "abc" }, usage);
            CollectionAssert.AreEqual(new[] { "hub.title" }, usage.Keys.Keys);
            CollectionAssert.IsSubsetOf(new[] { "dialogue.first", "dialogue.second" }, usage.Mentions.Keys.ToArray());
        }

        [Test]
        public void TheTablesOfTheGameAreInOrder() =>
            Assert.IsEmpty((string[])Editor("Errors"), "Mashed! > 18 lists them with their files");
    }
}
