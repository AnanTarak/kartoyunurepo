# Hikâye, kayıt slotları, merkez, pasifler, atmosfer: dosya haritası ve ortak sözleşme

Beş agent projenin kendi kopyasında çalışır. Bir dosyanın tek sahibi vardır; sahibi olmayan ona yazmaz, koordinatöre söyler.
Var olan sahneler, `.asset` ve `.prefab` dosyaları elle değiştirilmez: her agent'ın kurucusu (`Install()`) eksikleri ekler,
ikinci kez çalışınca hiçbir şeyi değiştirmez. "Mashed! > 17" (`StoryInstaller`) hepsini sırayla çağırır.

## Kim neye dokunur

| Agent | Kod | İçerik |
|---|---|---|
| A: slotlar, merkez, sandbox | `Data/Slots/**`, `Data/SaveFile.cs`, `Data/DeckStorage.cs`, `Data/DeckData.cs`, `Data/RivalDeckRules.cs`, `Data/Unlock*.cs`, `Data/Progress/**`, `UI/Menu/**`, `UI/Campaign/**`, `UI/Shop/**`, `UI/Hatch/**`, `UI/Almanac/**`, `UI/CardInspectPopup.cs`, `UI/MatchController.cs`, `UI/BoardInput.cs`, `UI/Hand*.cs`, yeni `UI/Hub/**`, `UI/Slots/**`, `UI/Sandbox/**`, `Editor/SlotHubBuilder*.cs`, `Editor/MenuSceneBuilder*.cs`, `Editor/CampaignBuilder*.cs`, `Editor/StartOverBuilder.cs`, `Editor/HatchSceneBuilder*.cs`, `Editor/ShopBuilder.cs`, `Editor/AlmanacBuilder.cs`, `Tests/Core/` (`Progress*`, `ShopRules*`, `PotOdds*`, `UnlockState*`, `Deck*`, `RivalDeck*`, `Campaign*`, yeni `SaveSlot*`), `Tests/PlayMode/` (`TestProfile`, `MenuTests`, `ShopTests`, `AlmanacTests`, `UpgradeTests`, `HatchFlowTests`, `CampaignFlowTests`, `RivalTests`, yeni `Slot*`, `Hub*`, `Sandbox*`) | sahneler `MainMenu`, `Campaign`, `Hatch`, yeni `Hub`, `Sandbox`; `_Saksi.starterPots`, `_Magaza`, `Units/patates_joe.storyCard` |
| B: çiftlik, diyalog | yeni `UI/Narrative/**`, yeni `UI/Farm/**`, `Editor/FarmSceneBuilder*.cs`, `BlenderSource/build_farm.py`, yeni testler `Narrative*`, `Farm*` | yeni sahne `Farm`, yeni `Assets/Art/Farm/**`, `Assets/Prefabs/Farm/**`, `Assets/Cards/Diyalog/**` |
| C: savaş kuralları | `Core/**`, `Events/**`, `Data/PotatoCardData.cs`, `Data/SynergyGroupSO.cs`, `UI/TurkishText*.cs`, `UI/MatchHud.cs`, `UI/NexusPlaque.cs`, `UI/UnitBadge.cs`, `UI/StatColor.cs`, `UI/TargetingPreview.cs`, `UI/Synergy*.cs`, `UI/CardView.cs`, `Editor/CombatTweaks.cs`, `Editor/PassiveUpdate.cs`, `Editor/RosterUpdate.cs`, `Editor/SampleCardGenerator.cs`, `Editor/SynergyAssets.cs`, diğer `Tests/Core/**`, `Tests/PlayMode/MatchHudTests.cs` | `Units/fritoz`, `Units/astronot`, `Units/vampir` (yalnızca pasif alanları), `Synergies/futuristik` (yalnızca yeni bayrak) |
| D: atmosfer ve efekt | `Arena/**`, `Pub/**`, `Editor/AtmosphereBuilder*.cs`, `Editor/` (`BattleBuilder*`, `BattleArt`, `UnitVfxArt`, `PubArt`, `StylizedMaterials`, `ToonMaterials`, `MatchSceneBuilder*`), `BlenderSource/build_storm.py`, `Tests/PlayMode/` (`ArenaStatusTests`, `BattleShowTests`, `MatchSceneTests`, `PubTests`, `ShowcaseTests`, `StylizedTests`, yeni `Atmosphere*`, `Storm*`, `Oil*`) | sahne `Match` (ışık ve efekt), `Assets/Art/Stylized/**`, yeni `Assets/Art/Atmosphere/**`, `Assets/Prefabs/Atmosphere/**` |
| E: metin tabloları, çerçeve dili | `Data/Localization/**`, `Editor/ZeldaUi*.cs`, `Editor/LocCheck.cs`, `Editor/UiArt.cs`, `Editor/UiFactory.cs`, `Tests/Core/Loc*` | `Assets/Resources/Localization/**`, yeni `Assets/Art/UI/Zelda/**` |
| Koordinatör | `Editor/StoryInstaller.cs`, `Editor/ProjectSetup.cs`, `Scripts/README.md`, bu dosya | birleştirme, son testler |

Durum: beş iş birleştirildi. Metinler tek tabloda: `Assets/Resources/Localization/strings.csv` (`key,tr,en`). Paralel çalışırken
her agent geçici bir `part_X.csv` dosyasına yazar, `LocCheck.MergeParts` bunları tabloya toplar. Anahtar öneki: `slot.` `hub.` `sandbox.` `online.` (A),
`farm.` `quest.` `dialogue.` `name.` (B), `passive.` `synergy.` (C), `arena.` (D), `ui.` (E).

## Ortak sözleşme

| Tür | Kim yazar | Kim okur |
|---|---|---|
| `Loc.T(key, args)`, `Loc.LanguageChanged` | E | hepsi |
| `SaveSlots.Active / Run / SaveRun`, `RunInfo` (`playerName`, `joeKnown`, `introDone`) | A | B |
| `SaveFile.PathOf(file)`: etkin slotun klasörü | A | A |
| `GameFlow.OpenFarm / OpenHub(HubPage) / FinishIntro(rules)` | A | B |
| `MatchNarrative.Raise(cue)`, `IsTalking`, `Hold / Release` | `MatchController` (A) bildirir ve bekler | B dinler |
| `PotatoCardData.IsStoryCard` | C (alan), A (havuzlar) | A |
| `MatchStateMachine.ReplaceDefinition(unitId, definition)` | C | A (sandbox) |
| `ZeldaUi.Frame / NamePlate / KeyPrompt` (editör) | E | A, B |
| `X.Install()` | sahibi | `StoryInstaller` |

## Kararlar

| Konu | Karar |
|---|---|
| Eski tek kayıt | İlk açılışta 1. slota kopyalanır, eski dosyalar yerinde kalır. Bu slotta giriş yapılmış sayılır ve Patates Joe karttadır |
| Slot silme | Dosya silinmez, `.onceki` adıyla kenara konur |
| İlk saksılar | 7 saksı + Patates Joe = 8 birim |
| Tamamlanma | %60 kazanılan bölüm, %40 sahip olunan kart |
| Online | Sunucu yok: slotun destesiyle yerel bir rakibe karşı oynanır ve ekranda böyle yazar |
| Sandbox | Hiçbir kayda yazmaz, ödül vermez. Yalnızca editörde ve geliştirme derlemesinde görünür |
| Ses ve yazı hızı | Diyalog ayarları kayda değil, bilgisayara aittir |
| İlk saksılardan sonra | Doğrudan eve dönülür; kaydedilmiş deste yoksa eldeki kartlar oynanır |
| Fritöz | Sahibinin o anki Nexus canının %35'i, aşağı yuvarlanır; kendi sahibini öldüremez |
| Astronot | Sahibinin her tur başında kendisi dahil bütün takıma +25, üst üste birikir; iki Astronot iki kez verir. Sinerji tamamlamasından sonra uygulanır |
| Vampir | Vuruşunun %35'i, yukarı yuvarlanır. Kalkana giden kısım sayılır, kaçınılan vuruş sayılmaz. Nexus'a ve karşılık vuruşu da emer. Can üst sınırı aşar ve sonraki iyileştirme ya da sinerji kaybı o fazlayı silmez |
| Fütüristik | Kademe kurulduğu anda üyelerin kalkanı dolar. Yalnızca bu grupta (yeni bayrak) |
