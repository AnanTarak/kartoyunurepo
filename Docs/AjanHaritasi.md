# Mashed! güncellemesi: dosya haritası ve ortak kontrat

Her agent projenin kendi kopyasında çalışır. Bir dosyanın tek sahibi vardır; sahibi olmayan ona yazmaz.
`.unity` sahneleri ve var olan `.asset` dosyaları elle değiştirilmez: üreticileri (menü "Mashed!") koordinatör
birleştirmeden sonra sırayla çalıştırır. Üreticiler dolu bir kart alanına dokunmaz.

## Kim neye dokunur

| Agent | Kod | İçerik |
|---|---|---|
| A: kurallar | `Core/**`, `Events/**`, `Data/` (`PotatoCardData`, `SpellCardData`, `SynergyGroupSO`, `DeckData`, `SpellVfx`), `Arena/**` (`ArenaCamera` hariç), `Editor/SynergyAssets.cs`, `Tests/Core/**` (B'nin iki testi hariç) | `Assets/Cards/Synergies/` |
| B: kadro | `Editor/` (`RosterUpdate`, `SampleCardGenerator`, `HandDrawnPotatoes`, `WorldArt`, `UnitVfxArt`, `PotatoPrefabs`), `Data/UnitVfx*.cs`, `Tests/Core/CardDataTests.cs`, `Tests/Core/HandDrawnCardTests.cs` | `Assets/Art/Cards/`, yeni kartlar, `Assets/Cards/SpellVfx`, `Assets/Cards/UnitVfx`, `Assets/Prefabs/Effects`, `Assets/Prefabs/Potatoes` |
| C: Blender ve ortam | `BlenderSource/**` (`build_logo.py` hariç), `Pub/**`, `Arena/ArenaCamera.cs`, `Editor/` (`PubArt`, `ValleyArt`, `BlenderImport`, `ProjectSetup`, `MatchSceneBuilder.cs`, `MenuSceneBuilder.cs`), `Tests/PlayMode/PubTests.cs` | `Assets/Art/Potatoes`, `Art/World`, `Art/Pub`, `Art/Valley` |
| D: arayüz | `UI/**`, `Editor/` (`MatchSceneBuilder.Ui.cs`, `MenuSceneBuilder.Ui.cs`, `UiFactory`, `PlaceholderArt`), `BlenderSource/build_logo.py`, `Tests/PlayMode/MenuTests.cs`, `MatchSceneTests.cs` | `Assets/Art/UI/`, `Assets/Prefabs/UI/` |
| Koordinatör | `Editor/AssetWriter.cs`, `README.md`, bu dosya | sahneler, birleştirme, testler |

İki sahne kurucusu bu yüzden ikiye bölündü: 3B kısım `MatchSceneBuilder.cs` / `MenuSceneBuilder.cs`, arayüz `*.Ui.cs`.

## Kimlikler

- Yeni birimler: `vampir`, `frankenstein`, `kurt_adam`. Yeni büyüler: `koruma_kalkani`, `zehir_sisesi`.
- Güncellenenler: `ninja`, `asci`, `gubre_takviyesi` (yalnızca görünüm, sayılar kalır).
- Sinerji grupları: `yaratiklar`, `mutfak`, `yakin_dovus`, `futuristik`, `nisancilar`, `eski_cag`, `buyulu`, `ekstrem_ikili`.
- Görseller: `Assets/Art/Cards/{id}.png`, `Assets/Art/UI/Synergy/{grup}.png`.
- Modeller: `Assets/Art/Potatoes/Models/{birim}.fbx`, `Assets/Art/World/Models/{büyü}.fbx`, `kalkan_balonu.fbx`.
- Efekt prefabları: `Assets/Prefabs/Effects/ShieldBubble.prefab`, `PoisonCloud.prefab` (B yapar, `ArenaEffects` gösterir).

## Kural kontratı

| Konu | Karar |
|---|---|
| Kalkan | `UnitCard.Shield`. Cana ve azami cana bağlı değil, üst üste eklenir, süresi yok. Her hasar önce kalkandan düşer. Fritöz'ün tahta silmesi hasar değil ölüm olduğu için kalkanı dinlemez. Birim ölünce ya da taraf değiştirince sıfırlanır |
| Kalkan büyüsü | `SpellEffect.ShieldUnit`, dost birim, `amount` = eklenen kalkan |
| Zehir | `SpellEffect.PoisonArea`, `CardType.SpellCard`: mermi değildir, Keskin Nişancı vuramaz. Hedef ve iki komşusu düşüşte eşit `amount` hasar alır, sonra sahibinin tur başlarında `poisonTurns` kez `poisonDamage` |
| Zehir üst üste | Yanma gibi: güçlü hasar ve uzun süre kazanır |
| Sinerji sayımı | Bir taraftaki farklı üye kart sayısı (aynı karttan ikisi bir sayılır). Taraf değiştiren birim yeni tarafına sayılır |
| Sinerji kademesi | Yalnızca ulaşılan en yüksek kademe geçerli. Üye çıkınca etki hemen kalkar |

## Veri

`SynergyGroupSO`: `id`, `displayName`, `description`, `icon`, `color`, `tiers[] { requiredUnits, description, effects[] { type, amount, scope } }`.
`PotatoCardData.synergyGroups`: `List<SynergyGroupSO>`, bir birim istediği kadar gruba girer.
Etki türleri: `BonusAttack`, `BonusAttackPercent`, `BonusMaxHp`, `ShieldOnTurnStart`, `HealOnTurnStart`. Kapsam: `Members`, `AllAllies`.

## Olaylar ve görünüm

| Tür | Alanlar |
|---|---|
| `UnitDamaged` | eklendi: `Absorbed`, `ShieldLeft`; `DamageKind.Poison` |
| `UnitShielded` | `UnitId`, `Added`, `Shield` |
| `UnitPoisoned` | `UnitId`, `DamagePerTurn`, `TurnsLeft` |
| `SynergyChanged` | `Side`, `GroupId`, `Count`, `Tier`, `PreviousTier` |
| `UnitView` | eklendi: `Shield`, `PoisonDamage`, `PoisonTurns` |
| `PlayerView.Synergies` | `SynergyView { GroupId, Count, Tier, Required, IsActive }`, etkin olanlar önce |
| `CardCatalog` | eklendi: `Synergy(id)`, `Members(id)` |
