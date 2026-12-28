# Macera, seviye, yükseltme, dolunay: dosya haritası ve ortak sözleşme

Beş agent projenin kendi kopyasında çalışır. Bir dosyanın tek sahibi vardır; sahibi olmayan ona yazmaz, koordinatöre söyler.
Sahneler ve var olan `.asset` / `.prefab` dosyaları elle değiştirilmez: "Mashed! > 15" (`ExpansionInstaller`) eksikleri ekler.
Kartların ATK, HP, metin, sinerji ve görsel alanlarına hiçbir araç yazmaz. Tek istisna: `ninja` ve `kurt_adam` için `rarity` ve `passive.type`.

## Kim neye dokunur

| Agent | Kod | İçerik |
|---|---|---|
| A: ekonomi, ilerleme, kopya ve yükseltme | `Data/Progress/**` , `Data/Unlock*.cs`, `UI/Shop/**`, `UI/Hatch/**`, `UI/Almanac/**`, `UI/CardInspectPopup.cs`, yeni `UI/TurkishText.Progress.cs`, `Editor/` (`EconomyBuilder`, `ProgressionAssets`, `ShopBuilder`, `AlmanacBuilder`, `HatchSceneBuilder*.cs`), `Tests/Core/` (`Progress*`, `PotOdds*`, `ShopRules*`, `UnlockState*`), `Tests/PlayMode/` (`ShopTests`, `HatchFlowTests`, `AlmanacTests`, yeni `UpgradeTests`) | `_Ekonomi`, `_Magaza`, `_Saksi`, `_Ilerleme` |
| B: savaş kuralları | `Core/**`, `Events/**`, `Data/PotatoCardData.cs`, `UI/` (`TurkishText.cs`, `MatchHud.cs`, `NexusPlaque.cs`, `TargetingPreview.cs`), `Editor/` (`ResultBuilder`, `RosterUpdate`, yeni `PassiveUpdate`), diğer `Tests/Core/**`, `Tests/PlayMode/MatchHudTests.cs` | `Units/ninja`, `Units/kurt_adam` (yalnızca iki alan) |
| C: oyun modu ve macera | `Data/Campaign/**`, `Data/RivalDeckRules.cs`, `Data/DeckStorage.cs`, `UI/Menu/` (`GameFlow`, `MainMenu`, `PauseMenu`, `VolumePanel`), yeni `UI/Campaign/**`, yeni `Arena/CampaignCamera.cs`, `Editor/` (`CampaignBuilder`, `MenuSceneBuilder*.cs`, `StartOverBuilder`, `RivalBuilder`), `Tests/Core/RivalDeckTests.cs`, yeni `CampaignTests`, `Tests/PlayMode/` (`MenuTests`, `RivalTests`, yeni `CampaignFlowTests`) | `_Macera`, `_Rakip`, `Assets/Cards/Macera/**`, sahne `Campaign` |
| D: çerçeve, efekt, şişe, dolunay gösterisi | `UI/` (`MatchController`, `BottleSpin`, `CardView`, `TableCard`, `HandCard`, `HandView`, `BoardRowView`, `GraveyardView`, `UnitBadge`, `ArenaOverlay`), `UI/Menu/` (`DeckCard`, `DeckBuilderView`), `Arena/` (`ArenaView`, `ArenaNight`, `ArenaCamera`, `ArenaEffects`, `PotatoFigure`, `UnitVfxPlayer`, `AudioManager`, yeni dosyalar), `Editor/` (`BattleBuilder`, `MatchSceneBuilder*.cs`, `UnitVfxArt`), `BlenderSource/build_bottle.py`, `Tests/PlayMode/` (`MatchSceneTests`, `ArenaStatusTests`, yeni `BattleShowTests`) | `Assets/Art/Battle/**`, `Assets/Prefabs/Battle/**`, `Prefabs/UI/Card.prefab` (yalnızca ekleyerek) |
| E: harita modeli ve shader | `BlenderSource/build_campaign.py`, `Arena/CampaignMap.cs`, `Editor/` (`CampaignArt`, `StylizedMaterials`, `ToonMaterials`, `BlenderImport`, `HandDrawnPotatoes`, `WorldArt`), `Assets/Art/World/Shaders/WindGrass.shader`, `Tests/PlayMode/StylizedTests.cs` | `Assets/Art/Campaign/**`, `Assets/Prefabs/Campaign/**`, `Assets/Art/Stylized/**` |
| Koordinatör | `Editor/ExpansionInstaller.cs`, `ProjectSetup`, `Tests/PlayMode/TestProfile.cs`, `Scripts/README.md`, bu dosya | birleştirme, sahneler, son testler |

Çalışma sırasında eklenenler: B ayrıca `SampleCardGenerator.cs`, `BoardHighlighter.cs` ve yeni `UI/LevelProgress.cs`;
E ayrıca `HandDrawnCardTests.cs`; D ayrıca `UnitVfx/ninja`, `UnitVfx/kurt_adam` (yalnızca boş `passiveEffect`) ve A'nın
`AlmanacController` ile `ShopCard` dosyalarında birer çağrı (kartın yükseltme kademesi).

## Ortak sözleşme

| Tür | Kim yazar | Kim okur |
|---|---|---|
| `EconomyConfig` (`_Ekonomi.asset`): XP, seviye, Nexus canı, yükseltme tablosu | A | hepsi |
| `ShopRules`, `PotRules`: fiyat, maç madalyası, satılmayanlar, saksı şansları | A | mağaza, saksı |
| `SaveData` sürüm 3: `copies[]` (id, extra, elite), `level`, `xp`, `chaptersWon`; alan yalnızca sona eklenir | `PlayerProgress` | hiç kimse doğrudan |
| `PlayerProgress`: `Level`, `Xp`, `NexusHp`, `EliteOf`, `ExtraCopies`, `CheckUpgrade`, `Upgrade`, `RewardMatch(won, chapter)`, `ChaptersWon` | A | B, C, D |
| `UnitView`: `Elite`, `BaseAttack`, `BaseMaxHp`. Kart yüzü "arttı mı" sorusunu bunlara sorar, karta değil | B | A, D |
| `WorldStateKind`, `AuraModifier`, olaylar `WorldStateChanged`, `UnitDodged`, `UnitRevived.Stacks`, `MatchView.World` | B | D |
| `ArenaNight.Rise / Set / ResetToDay` ve `MashedNight.hlsl` (`_MashedNight...`) | D değerleri sürer, E shader'da okur | |
| `BottleSpin.Spin(playerBegins)` | D | `MatchController` |
| `CampaignRules.Chapters`, `GameFlow.Chapter / OpenCampaign / LeaveMatch` | C | `MatchController` |
| `CampaignMap.Stops / Paths` | E | C |

## Kararlar

| Konu | Karar |
|---|---|
| Yükseltme çarpanı | Kartın temel değerinin 1,5 / 2 / 2,5 katı: her adım temel değerin %50'si |
| Yükseltme | Oyuncu almanakta "Yükselt"e basar, kopyalar harcanır |
| Kopya | İlk 8 saksı tekrar vermez. Sonra saksı ve mağaza sahip olunan birimi yeniden verebilir; son kademesine yetecek kopyası olan kart artık çıkmaz ve satılmaz |
| XP | Eşikler seviye başınadır, her seviye 0'dan başlar |
| Seviye ödülü | 1 saksı + biten seviye x 500 madalya |
| Maç ödülü | Kazanınca da kaybedince de 60 madalya; XP 100 / 30 |
| Büyücü | Mezarlıktan arka arkaya her dirilişte temel değer yeniden x1,5. Desteye dönerse sayaç sıfırlanır |
| Dolunay | Aynı türden etkilerin en güçlüsü sayılır, çarpılmaz. Son kaynak gidince gündüz olur |
| Kaçınma | Birim ve büyü vuruşlarını keser; yanma ve zehrin tur başı hasarını ve Fritöz'ün silmesini kesmez |

## Çakışma riskleri

| Risk | Önlem |
|---|---|
| Aynı sahneye üç agent ekleme yapar | Kimse sahne teslim etmez. Herkesin kendi `AddTo` yöntemi var, birleşik projede tek kez çalışır |
| `Card.prefab` hem elde hem masada hem mağazada | Yalnızca D, yalnızca ekleyerek |
| Gece etkisi pub'a sızar | Ortam ışığı, güneş ve pub materyalleri değişmez. Yalnızca `ApplyArenaNight` çağıran shader'lar ve kendi katmanındaki ışıklar |
| 2000 canla Fritöz'ün 1500 bedeli | Değer kullanıcının, değişmez. Bot kendini öldürecekse oynamaz |
| Eski kayıt dosyası | Yeni alanlar varsayılanla gelir, hiçbir alan silinmez |
