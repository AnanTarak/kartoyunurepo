# Denge, eğitim maçı, kart metinleri, harita ışığı, bahçe: dosya haritası ve ortak sözleşme

Dört agent projenin kendi kopyasında çalışır. Bir dosyanın tek sahibi vardır; sahibi olmayan ona yazmaz, koordinatöre söyler.

## Kim neye dokunur

| Agent | Kod | İçerik |
|---|---|---|
| A: savaş dengesi, XP, eğitim maçı | `Core/**`, `Events/**`, `Data/**` (Localization hariç), `UI/MatchController.cs`, `UI/MatchHud.cs`, `UI/UnitBadge.cs`, `UI/LevelProgress.cs`, `UI/TurkishText*.cs`, `UI/TargetingPreview.cs`, `UI/BoardHighlighter.cs`, `UI/Menu/GameFlow.cs`, `UI/Hatch/**`, `UI/Narrative/MatchDialogue*.cs`, `UI/Narrative/MatchNarrative.cs`, `Arena/ArenaView.cs`, yeni `UI/Tutorial/**`, `Editor/` (`CampaignChapters`, `EconomyBuilder`, `Progression*`, `MatchSceneBuilder*`) | `Cards/_Macera`, `Cards/Macera/**`, `Cards/_Ekonomi`, `Cards/_Ilerleme`, yeni `Cards/Egitim/**`, `Cards/Diyalog/egitim_*`, `Cards/Diyalog/Resources/MatchDialogue.asset`, `Scenes/Match.unity` |
| B: kart metinleri, nadirlik, diyalog | `UI/CardView.cs`, `UI/CardFrameStyle.cs`, `UI/Almanac/**`, `UI/Shop/**`, `UI/Menu/DeckCard.cs`, `UI/Narrative/` (`NarrativeInput`, `DialogueBox`, `DialogueScript`, `DialogueSpeaker`), `UI/Farm/FarmController.cs`, `Editor/` (`FarmSceneBuilder.Dialogue`, `AlmanacBuilder`, `SampleCardGenerator`) | `Cards/Units/*` (yalnızca `description`), `Cards/Diyalog/ciftlik_*`, `Prefabs/UI/Card*`, `Cards/Diyalog/Resources/DialogueBox.prefab`, `Scenes/Farm.unity` içinde yalnızca `visits` listesi |
| C: harita ve bahçe | `UI/Campaign/**`, `Arena/Campaign*.cs`, yeni `UI/Farm/Farm*Wander*.cs`, `Editor/` (`CampaignBuilder*`, `CampaignArt`, `FarmSceneBuilder` ve `.Art`), `BlenderSource/build_campaign.py` | `Scenes/Campaign.unity`, `Prefabs/Campaign/**`, `Art/Campaign/**`, `Scenes/Farm.unity` |
| D: merkezde isim | `UI/Hub/**`, `UI/Narrative/` (`NameEntry`, `PlayerName`), `Data/Slots/**` (yalnızca okur), `Editor/SlotHubBuilder.Hub.cs` | `Scenes/Hub.unity` |
| Koordinatör | `Scripts/README.md`, bu dosya, "Nexus" adının kaldırılması | birleştirme, son testler |

Testler: her agent kendi yeni test sınıfını ekler; değişikliğinin kırdığı var olan testi kendisi uyarlar ve raporda söyler.
Metinler: herkes `Assets/Resources/Localization/part_<harf>.csv` dosyasına yazar; `strings.csv` satırını değiştirmek gerekiyorsa raporda yazar.

## Ortak sözleşme ve kararlar

| Konu | Karar |
|---|---|
| Ad | "Nexus" kodda, metinde ve sahnelerde kalktı: `PlayerHp`, `AttackPlayer`, `GuardPlayer`, `rivalHp`, "Oyuncu Canı" |
| Boss | `CampaignRules.Chapter.boss`; 5, 10, 15 ve 20. bölümler. A sayılarını verir, C haritada gösterir |
| Yeni gelen kart | Elden oynanan ya da mezarlıktan dönen birim, sahibinin bir sonraki tur başına kadar bütün hasarın yarısını alır. Akıl çelmeyle geçen birim almaz. Fritöz'ün tahtayı silmesi hasar değil, ölümdür |
| Oyuncu Canı | 1. seviye 1000, seviye başına +500, 9. seviyede 5000 |
| XP | Maç XP'si (100/30) bir çarpanla (2.5) çarpılır; ikisi de `_Ekonomi` içinde |
| Eğitim maçı | Yeni kayıtta 7 saksıdan sonra merkeze değil, sabit desteli 1. bölüme girilir. Eski kayıtlar zorlanmaz |
| Bahçe | Var olan `Farm` sahnesi; merkezdeki "Tarlaya Çık" oraya götürür |
