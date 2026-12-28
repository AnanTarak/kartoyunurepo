# Koleksiyon, mağaza, saksı ve değişken rakip: dosya haritası ve ortak sözleşme

Her agent projenin kendi kopyasında çalışır. Bir dosyanın tek sahibi vardır; sahibi olmayan ona yazmaz, koordinatöre söyler.
Sahneler ve var olan `.asset` / `.prefab` dosyaları elle değiştirilmez: menü "Mashed! > 12" (`ProgressionInstaller`)
eksikleri var olan sahnelere ekler. Kart dosyalarına (ATK/HP, metin, referans) hiçbir araç yazmaz.

## Kim neye dokunur

| Agent | Kod | İçerik |
|---|---|---|
| A: ilerleme ve ekonomi | `Core/Progress/**`, `Data/Progress/**`, `Data/` (`UnlockState`, `UnlockRules`, `DeckStorage`, `DeckData`, `SaveFile`), `Editor/ProgressionAssets.cs`, `Tests/Core/` (`UnlockStateTests`, yeni `ProgressTests`, `PotOddsTests`, `ShopRulesTests`), `Tests/PlayMode/TestProfile.cs` | `Assets/Cards/_Ilerleme`, `_Saksi`, `_Magaza`, `_KilitKurallari` |
| B: değişken rakip | `Core/Decks/**`, `Data/RivalDeckRules.cs`, `UI/` (`MatchController`, `MatchHud`), `Editor/` (`RivalBuilder`, `MatchSceneBuilder*.cs`), `Tests/Core/RivalDeckTests.cs`, `Tests/PlayMode/` (`MatchHudTests`, `MatchSceneTests`, yeni `RivalTests`) | `Assets/Cards/_Rakip.asset` |
| C: saksı ve kırılma sahnesi | `BlenderSource/build_pot.py`, `Arena/Hatch/**`, `Editor/` (`PotArt`, `HatchSceneBuilder.cs`), `Tests/PlayMode/HatchStageTests.cs` | `Assets/Art/Pot/**`, `Assets/Prefabs/Pot/**` |
| D: mağaza, akış, ses | `UI/Shop/**`, `UI/Hatch/**`, `UI/Menu/**`, `UI/Almanac/**`, `UI/` (`CardInspectPopup`, `CardView`, `TurkishText`), `Audio/**`, `Arena/AudioManager.cs`, `Editor/` (`ShopBuilder`, `HatchSceneBuilder.Ui.cs`, `MenuSceneBuilder*.cs`, `AlmanacBuilder`, `UiFactory`), `Tests/PlayMode/` (`MenuTests`, `AlmanacTests`, `MusicTests`, yeni `ShopTests`, `HatchFlowTests`) | `Assets/Audio/`, `Assets/Prefabs/UI/`, `Assets/Art/UI/` |
| Koordinatör | `Core/Progress/WeightedPick.cs`, `UI/Menu/GameFlow.cs`, `Editor/` (`ProgressionInstaller`, `SceneEdit`, `ProjectSetup`, `AssetWriter`), `Scripts/README.md`, bu dosya | sahneler, birleştirme, son testler |

## Kayıt: `collection.json` (`SaveData`, sürüm 2)

| Alan | Anlamı |
|---|---|
| `version` | 2. Alan yalnızca sona eklenir; eski dosyada olmayan alan varsayılanını alır |
| `unlockEverything` | Test için elle `true`: her kart açık |
| `unlocked[]` | Açılan birim ve büyülerin kimlikleri |
| `medals` | Madalya bakiyesi |
| `starterPotsOpened` | İlk 8 saksıdan kaçı kırıldı. 8 olunca ilk açılış biter |
| `boughtPots` | Mağazadan alınıp henüz kırılmamış saksılar |
| `starterDone` | İlk açılış bitti. Saksı sayısı sonradan artırılsa da bitmiş kalır |

- Tek yazan `PlayerProgress`. Ödeme ve kazanç, animasyondan önce diske yazılır: oyun yarıda kapanınca hak kaybolmaz, tekrar da etmez.
- Okunamayan dosya silinmez, ilk kayıtta `collection.bozuk.json` adını alır.
- `StarterDone`, oyuncunun birimi 8'den azsa da `false` olur; `false` iken kırılacak saksı her zaman vardır.
- "Ayarlar > Baştan Başla" koleksiyonu ve desteyi `*.onceki.json` adıyla saklar (varsa `onceki2`, `onceki3`...), oyuncu 8 saksıya döner.
- Parası ödenmiş bir saksıya birim kalmazsa saksının ücreti geri verilir.
- Deste ayrı dosyada (`deck.json`) kalır. Koleksiyondan önceki deste `deck.onceki.json` olarak bir kez kopyalanır.

## `UnlockSource`

| Değer | Mağaza | Saksı |
|---|---|---|
| `ShopOrPot = 0` | satılır | birimse çıkar |
| `PotOnly = 1` | satılmaz, siluet ve ipucu görünür | çıkar |

Alan kartlarda değil `_Magaza.asset` tablosundadır (kart, fiyat, kaynak); kart dosyaları bu yüzden hiç değişmez.
Saksıdan yalnızca birim çıkar, bu nedenle büyü her zaman satılıktır.

## Kurallar

| Konu | Karar |
|---|---|
| Başlangıç | 24 birimin hepsi kilitli, `ketcap_roketi` ve `sifali_kompost` açık |
| Saksı | Önce nadirlik (%70 / 20 / 8 / 2), sonra o nadirlikten eşit şansla kart |
| Tekrar | Saksı sahip olunan kartı vermez. Biten nadirliğin payı kalanlara oranlarıyla dağılır |
| Madalya | Sonuna kadar oynanan maç öder; yarıda bırakılan ödemez |
| Rakip destesi | Her `StartMatch` yeni deste kurar, "Tekrar oyna" da öyle. 8–20 birim, 0–6 büyü |
| Rakibin gücü | Oyuncununki kadar ya da bir eksik kart. `playerInfluence` 1 iken nadirlikte oyuncunun destesine yetişir, 0 iken yalnızca ağırlıklar sayılır |

## Bağlantı noktaları

| Tür | Kullanım |
|---|---|
| `GameFlow.Progress(rules)` | Oturum boyunca tek `PlayerProgress` |
| `PlayerProgress` | `Unlocks`, `Medals`, `StarterDone`, `PotsWaiting`, `UnitsInPots`, `OpenPot()`, `Check/Buy(card)`, `CheckPot/BuyPot()`, `RewardMatch(won)`, `Changed` |
| `HatchStage` | `NewPot()`, `CanTap`, `Damage`, `IsPotAt(ekran)`, `Tap()` (son vuruşta `true`), `Reveal(kart)`, olay `Moment(PotMoment, Rarity)` |
| `GameFlow` | `OpenHatch()`, `OpenMenu(MenuPage)`, `NextPage` |
| `WeightedPick.Index` | Saksı ve rakip destesi aynı ağırlıklı çekilişi kullanır |
| `DeckData.Ready(koleksiyon, kilitler)` | Hazır deste: sahip olunan her şey, sınırlar içinde |
