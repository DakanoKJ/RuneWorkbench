# Каталог CC0-ассетов для визуала и видео — Rune Workbench

Все перечисленные ниже источники и паки распространяются по лицензии **CC0 1.0 Universal (Public Domain)** — их можно свободно использовать в самой игре, демонстрационных/промо-видео и курсовой работе без обязательного указания авторства.

> **Правило гигиены лицензий:** подключаем только строго **CC0 1.0**. При скачивании с агрегаторов (`Freesound`, `OpenGameArt`, `Poly Pizza`) обязательно включать фильтр `CC0` и фиксировать прямую ссылку на источник в реестре ниже. Площадки с собственной лицензией (Pixabay, Pexels и т.п.) сюда не включаются.

---

## 1. 3D-модели: артефакты и декор верстака (`Assets/_Project/Art/Artifacts/`)

Ориентир для Meta Quest: low-poly геометрия, общие текстурные атласы, минимум draw calls, форматы `.FBX` / `.glTF`.

| Пак / источник | Ссылка | Лицензия | Что берём для Rune Workbench |
|---|---|---|---|
| **Quaternius — Fantasy Props MegaKit** | https://quaternius.com | CC0 1.0 | Флаконы/зелья (**Эликсир прозрения**), факелы и фонари (**Вечный факел**, **Фонарь феникса**), книги, свитки, мешочки с монетами |
| **Quaternius — Ultimate RPG Items** | https://quaternius.com | CC0 1.0 | Амулеты, медальоны, короны/диадемы (**Амулет света**, **Оберег странника**, **Венец рун**), монеты |
| **Poly Pizza (фильтр CC0)** | https://poly.pizza | CC0 1.0 | Точечный добор отдельных low-poly предметов (кристаллы, амулеты, свечи) от Quaternius / Kenney |
| **KayKit — Dungeon Remastered Pack** | Itch.io / GitHub / Asset Store | CC0 1.0 | Стилизованный декор на одном атласе 1024×1024: свечи, книги, сундуки, стойки для оформления `OrderBoard`, `IngredientShop` и постамента `DeliveryPortal` |

### Привязка моделей к 6 рецептам (`CraftedArtifact`)

| Рецепт (`id`) | Название | Тир | Руна | Целевой образ 3D-модели | Папка назначения |
|---|---|---|---|---|---|
| `amulet` | Амулет света | 0 | Соулу | Светящийся медальон / кулон | `Assets/_Project/Art/Artifacts/` |
| `torch` | Вечный факел | 0 | Кеназ | Магический факел с тёплым пламенем | `Assets/_Project/Art/Artifacts/` |
| `ward` | Оберег странника | 1 | Турисаз | Рунный щиток / талисман | `Assets/_Project/Art/Artifacts/` |
| `elixir` | Эликсир прозрения | 1 | Соулу | Стеклянный флакон со светящейся жидкостью | `Assets/_Project/Art/Artifacts/` |
| `lantern` | Фонарь феникса | 1 | Кеназ | Кованый фонарь с оранжевым свечением | `Assets/_Project/Art/Artifacts/` |
| `crown` | Венец рун | 2 | Турисаз | Золотая корона / венец с кристаллами | `Assets/_Project/Art/Artifacts/` |

---

## 2. PBR-текстуры для URP Lit (`Assets/_Project/Art/Materials/`)

Для Quest оптимально скачивать **1K (1024×1024)** — карты BaseColor, Normal, Roughness, AO.

| Источник | Ссылка | Лицензия | Применение в проекте |
|---|---|---|---|
| **ambientCG** | https://ambientcg.com | CC0 1.0 | *Wood / Planks* → доска `OrderBoard` и полка `IngredientShop`; *Stone / Marble* → постамент и кольцо `DeliveryPortal`; *Metal / Gold / Brass* → оправы кнопок и артефактов |
| **Poly Haven Textures** | https://polyhaven.com/textures | CC0 1.0 | Фотосканированные дерево, камень и металл для более выразительного контраста в Passthrough и крупных планов в видео |

---

## 3. VFX-спрайты частиц и рамки UI (`Assets/_Project/Art/VFX/`, `Assets/_Project/Art/UI/`)

| Пак | Ссылка | Лицензия | Применение в проекте |
|---|---|---|---|
| **Kenney — Particle Pack** | https://kenney.nl/assets/particle-pack | CC0 1.0 | ~80 спрайтов 512×512 (искры, мягкие свечения, кольца, дым) → замена стандартных частиц в `WorkbenchVfx` и вихря `DeliveryPortal` |
| **Kenney — Fantasy UI Borders** | https://kenney.nl/assets/fantasy-ui-borders | CC0 1.0 | 130+ фэнтези-рамок и панелей (9-slice) → оформление `OrderBoard`, `IngredientShop`, кнопок `FingerButton` и титров/плашек для видео |

---

## 4. Аудио для игры и промо-видео (`Assets/_Project/Audio/`)

В `WorkbenchAudio.cs` уже предусмотрены инспекторные слоты `successClip`, `failureClip`, `coinClip`, `strokeTickClip`, `purchaseClip` (процедурный синтез используется только как запасной вариант).

| Источник | Ссылка | Лицензия | Что берём |
|---|---|---|---|
| **Kenney — RPG Audio** | https://kenney.nl/assets/rpg-audio | CC0 1.0 | 50+ OGG: перелистывание страниц, звон/обращение с предметами, дерево/ткань → `purchaseClip`, захват ингредиентов |
| **Kenney — Interface Sounds** | https://kenney.nl/assets/interface-sounds | CC0 1.0 | ~100 UI-кликов и подтверждений → `FingerButton`, выбор стола, системные уведомления |
| **Freesound.org** *(фильтр CC0)* | https://freesound.org | CC0 1.0 | Точечные магические SFX и переходы для видео: `magic sparkle`, `spell chime`, `potion bubbling`, `coin clink`, `magic whoosh`, `fizzle fail` → `successClip`, `failureClip`, `coinClip`, `strokeTickClip` |
| **OpenGameArt.org** *(фильтр CC0)* | https://opengameart.org | CC0 1.0 | Фоновые фэнтези-лупы для видео и игры (теги `ambient`, `mystical`, `medieval`, `tavern`) + эмбиент вроде `Fireplace Sound Loop` |

---

## 5. Реестр подключённых ассетов

Заполняется по мере добавления файлов в `Assets/_Project/Art/` и `Assets/_Project/Audio/`.

| Файл / папка в проекте | Источник / URL | Лицензия | Назначение | Статус |
|---|---|---|---|---|
| `Assets/_Project/Art/VFX/VFX_OrangeSpark.png` (`spark_05.png`) | Kenney Particle Pack (`https://kenney.nl/assets/particle-pack`, зеркало `Calinou/kenney-particle-pack`) | CC0 1.0 | Летящие оранжевые искры при черчении рун (`WorkbenchVfx.sparkTexture`) | **Подключено** |
| `Assets/_Project/Art/VFX/VFX_PortalSwirl.png` (`magic_05.png`) | Kenney Particle Pack (`https://kenney.nl/assets/particle-pack`, зеркало `Calinou/kenney-particle-pack`) | CC0 1.0 | Круглый светящийся магический вихрь `DeliveryPortal` (`Portal_Swirl.mat`) | **Подключено** |
| `Assets/_Project/Art/VFX/VFX_Burst.png` (`star_08.png`) | Kenney Particle Pack (`https://kenney.nl/assets/particle-pack`, зеркало `Calinou/kenney-particle-pack`) | CC0 1.0 | Вспышка успешного крафта и портала (`WorkbenchVfx.burstTexture`) | **Подключено** |
| `Assets/_Project/Art/VFX/VFX_Smoke.png` (`smoke_04.png`) | Kenney Particle Pack (`https://kenney.nl/assets/particle-pack`, зеркало `Calinou/kenney-particle-pack`) | CC0 1.0 | Дым при ошибке крафта (`WorkbenchVfx.smokeTexture`) | **Подключено** |
| `Assets/_Project/Art/UI/UI_FantasyBorder.png` (`panel-border-009.png`, Double) | Kenney Fantasy UI Borders (`https://kenney.nl/assets/fantasy-ui-borders`) | CC0 1.0 | Золотистая фэнтези-рамка `OrderBoard` и `IngredientShop` (`UI_FantasyBorder.mat`) | **Подключено** |
| `Assets/_Project/Audio/SFX/SFX_Success.ogg` (`confirmation_002.ogg`) | Kenney Interface Sounds (`https://kenney.nl/assets/interface-sounds`) | CC0 1.0 | Успешный крафт / доставка (`WorkbenchAudio.successClip`) | **Подключено** |
| `Assets/_Project/Audio/SFX/SFX_Failure.ogg` (`error_006.ogg`) | Kenney Interface Sounds (`https://kenney.nl/assets/interface-sounds`) | CC0 1.0 | Ошибка крафта (`WorkbenchAudio.failureClip`) | **Подключено** |
| `Assets/_Project/Audio/SFX/SFX_Purchase.ogg` (`select_005.ogg`) | Kenney Interface Sounds (`https://kenney.nl/assets/interface-sounds`) | CC0 1.0 | Покупка ингредиента (`WorkbenchAudio.purchaseClip`) | **Подключено** |
| `Assets/_Project/Audio/SFX/SFX_StrokeSpark.ogg` (`tick_001.ogg`) | Kenney Interface Sounds (`https://kenney.nl/assets/interface-sounds`) | CC0 1.0 | Искра штриха руны (`WorkbenchAudio.strokeTickClip`) | **Подключено** |
| `Assets/_Project/Audio/SFX/SFX_Coin.ogg` (`handleCoins.ogg`) | Kenney RPG Audio (`https://kenney.nl/assets/rpg-audio`) | CC0 1.0 | Звон монет при покупке/возврате/награде (`WorkbenchAudio.coinClip`) | **Подключено** |
| `Assets/_Project/Audio/Music/BGM_Workshop.mp3` (`FantasyOrchestralTheme_1.mp3`) | OpenGameArt (`https://opengameart.org/content/fantasy-orchestral-theme`) | CC0 1.0 | Фоновая фэнтези-музыка игры (`WorkbenchAudio.musicClip`) и промо-видео | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_amulet.fbx` (`Key_Gold.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `amulet` («Амулет света») | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_torch.fbx` (`Torch_Metal.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `torch` («Вечный факел») | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_ward.fbx` (`Shield_Wooden.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `ward` («Оберег странника») | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_elixir.fbx` (`Potion_4.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `elixir` («Эликсир прозрения») | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_lantern.fbx` (`Lantern_Wall.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `lantern` («Фонарь феникса») | **Подключено** |
| `Assets/_Project/Art/Artifacts/ART_crown.fbx` (`Chalice.fbx`) | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-артефакт рецепта `crown` («Венец рун») | **Подключено** |
| `Assets/_Project/Art/Artifacts/Textures/T_Trim_{Metal,Props,Furniture}_{BaseColor,Normal}.png` | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | URP Lit PBR-текстуры (512px) для 3D-артефактов | **Подключено** |
| `Assets/_Project/Art/UI/Textures/T_Wood051_{Color,NormalGL,Roughness}.jpg` | ambientCG `Wood051` 1K (`https://ambientcg.com/view?id=Wood051`) | CC0 1.0 | PBR-текстуры дерева для доски `OrderBoard`, полки `IngredientShop` и `MrControlPanel` (`UI_Wood.mat`) | **Подключено** |
| `Assets/_Project/Art/UI/Textures/T_Paper001_{Color,NormalGL}.jpg` | ambientCG `Paper001` 1K (`https://ambientcg.com/view?id=Paper001`) | CC0 1.0 | Фактура пергамента для листа заказа `OrderBoard` (`UI_Parchment.mat`) | **Подключено** |
| `Assets/_Project/Art/VFX/VFX_WeldSpark.png` (`circle_05.png`) | Kenney Particle Pack (`https://kenney.nl/assets/particle-pack`, зеркало `Calinou/kenney-particle-pack`) | CC0 1.0 | Ядро для вытянутых «сварочных» искр (`Stretched Billboard`, `WorkbenchVfx.sparkTexture`) и искр портала | **Подключено** |
| `Assets/_Project/Art/Props/PROP_{Candle,CandleStick,Scroll,CoinPile}.fbx` | Quaternius Fantasy Props MegaKit (`https://quaternius.itch.io/fantasy-props-megakit`) | CC0 1.0 | 3D-декор (в архиве проекта, снят со стенда для чистоты UI) | Архив |
| `Assets/_Project/Art/UI/Fonts/Liber-Struct.ttf` (`LiberStruct_SDF.asset`) | GGBotNet Fonts CC0 (`https://github.com/ggbotnet/fonts-cc0`, `LICENSE` CC0 1.0 Universal) | CC0 1.0 | Стилизованный рунический шрифт с полной кириллицей (1187 глифов) для всего UI в MR | **Подключено** |
| `Assets/_Project/Art/Ingredients/Models/ING_*.fbx` + `Assets/_Project/Art/Artifacts/ART_*.fbx` (10 моделей v2 + `BaseColor`/`Emission`) | Собственные стилизованные 3D-модели проекта, созданные в Blender 5.3.1 (v2 с филигранью, живописными текстурами и без мипмапов) | CC0 1.0 (оригинал проекта) | Все 4 ингредиента и все 6 готовых артефактов | **Подключено** |
| `Assets/_Project/Art/VFX/VFX_PortalDroplet.png` (`Portal_Droplets.mat`) | Собственный процедурный спрайт жидкой капли (256×256 RGBA, Blender Python) | CC0 1.0 (оригинал проекта) | Архив (заменено на 3D-монеты) | Архив |
| `Assets/_Project/Art/VFX/VFX_GoldCoin.fbx` + `T_GoldCoin_{BaseColor,Emission}.png` (`M_GoldCoin.mat`) | Собственная стилизованная 3D-монета (56 полигонов, Blender 5.3.1) | CC0 1.0 (оригинал проекта) | Всплеск 3D-монет из `DeliveryPortal` с отскоком от реального стола | **Подключено** |
| `Assets/_Project/Art/UI/AppIcon_RuneWorkbench.png` | Собственная иконка приложения 512×512 (Blender Python) | CC0 1.0 (оригинал проекта) | Иконка приложения `com.RuneWorkbench.MR` в библиотеке Meta Quest 3 | **Подключено** |
