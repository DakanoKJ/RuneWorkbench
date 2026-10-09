# Технический стек — Rune Workbench (MR)

## Платформа и движок

| Компонент | Технология | Примечание |
|---|---|---|
| Целевое устройство | Meta Quest 3 | color passthrough + Depth API — обязательные требования |
| Движок | **Unity 6 (6000.6.0f1)** | минимум для Meta XR SDK — 6000.0.66f2, рекомендуется 6.1+ |
| Render Pipeline | URP (Universal Render Pipeline) | Built-in просядет по FPS при одновременной работе MRUK + Depth API |
| Color Space | Linear | требование Meta XR SDK |
| Платформа сборки | Android | Min API **29**, Scripting Backend: **IL2CPP**, Target Architecture: **ARM64** |

## MR-специфичные SDK

| SDK/API | Назначение |
|---|---|
| **Unity OpenXR Plugin** | XR-провайдер. На Unity 6 + Meta XR SDK v74+ используется именно OpenXR; Oculus XR Plugin объявлен устаревшим |
| **Meta XR Core SDK** (`com.meta.xr.sdk.core`) | базовый пакет: OVRManager, passthrough, Building Blocks |
| **Scene API / MRUK** (Mixed Reality Utility Kit) | сканирование комнаты, анкеры поверхностей (стол, пол, стены) |
| **Passthrough API** | вывод видео с камер устройства как фон сцены |
| **Depth API** | occlusion — реальные объекты корректно перекрывают виртуальные |
| **Meta XR Interaction SDK** | hand tracking, grab-жесты, рисование пальцем |

### Про взаимодействие: один стек, без смешивания

Изначально в стеке значился и XR Interaction Toolkit, и Meta Interaction SDK.
**Решение: оставлен только Meta XR Interaction SDK.** Hand tracking здесь
первичный и единственный способ ввода, а Meta Interaction SDK даёт готовые
hand-grab и pinch-взаимодействия «из коробки». Параллельная работа двух
систем взаимодействия на одних и тех же руках — источник конфликтов при
захвате объектов, поэтому XRI из проекта исключён.

### Установка пакетов

В `Packages/manifest.json` прописан scoped registry Meta:

```json
"scopedRegistries": [
  { "name": "Meta XR", "url": "https://npm.developer.oculus.com",
    "scopes": ["com.meta.xr", "com.meta"] }
]
```

Зонтичного пакета `com.meta.xr.sdk.all` в этом реестре нет — All-in-One SDK
раздаётся только через Unity Asset Store, и половина его содержимого (Voice,
Platform, Haptics) проекту не нужна. Поэтому в `dependencies` прописаны
ровно четыре пакета, версия 205.0.0:

| Пакет | Зачем |
|---|---|
| `com.meta.xr.sdk.core` | ядро, passthrough, OVRManager |
| `com.meta.xr.sdk.interaction` | базовый Interaction SDK |
| `com.meta.xr.sdk.interaction.ovr` | привязка Interaction SDK к рукам OVR |
| `com.meta.xr.mrutilitykit` | MRUK: комната, анкеры поверхностей |

Остальное Unity подтянет как зависимости (`com.unity.xr.hands`,
Newtonsoft.Json, TextMeshPro). XR-провайдер OpenXR включается отдельно —
через Project Settings → XR Plug-in Management, чтобы Unity сама подобрала
версию плагина под сборку редактора. Дальше — Meta XR Project Setup Tool,
который исправит оставшиеся настройки проекта под Quest.

## Алгоритмы

| Задача | Решение |
|---|---|
| Распознавание нарисованных рун | **Dollar-1 Gesture Recognizer** — resample → rotate to indicative angle → scale to unit square → translate to origin → path distance между траекторией и эталоном. Параметры реализации: 64 точки, квадрат 250 единиц, поиск угла золотым сечением в пределах ±45° с точностью 2° |
| Проекция жеста в 2D | траектория кончика пальца проецируется на **плоскость столешницы** (анкер Table из MRUK) — руны чертятся по плоскому столу |
| Прогрессия сложности заказов | тиры сложности (`difficultyTier`) с постепенным открытием новых рецептов |

### Инвариантность к повороту как параметр исследования

У каждой руны есть флаг `rotationInvariant`. Включённый — классический
Dollar-1, руну можно чертить под любым углом к столу. Выключенный — поворот
считается другим символом. Замеры на синтетических траекториях показывают,
насколько это разные режимы:

| Сравнение | Инвариантность вкл. | выкл. |
|---|---|---|
| та же фигура крупнее и смещена | 0.999 | 0.999 |
| та же фигура, повёрнутая на 90° | 0.999 | 0.137 |
| дрожание руки | 0.971 | — |
| круг против прямой линии | 0.378 | — |

Материал для исследовательской главы: инвариантность спасает от того, что
игрок стоит к столу под углом, но сближает руны, отличающиеся только
ориентацией. Выбор режима на руну — способ не платить за это глобально.

## Среда разработки и тестирования

Устройство — Quest 3, подключение только через **Meta Quest Link**. Отсюда
порядок проверки:

| Что проверяется | Где |
|---|---|
| Игровой цикл, заказы, счёт, алгоритм Dollar-1 | Unity Editor, плоская сцена, ввод мышью — без шлема |
| Passthrough, hand tracking, MRUK | Editor Play Mode через Quest Link (живые данные комнаты со шлема) либо на симулированных данных комнаты MRUK |
| Depth API / occlusion, реальный FPS | только сборка APK на устройство |

Ключевое следствие для архитектуры: игровая логика вынесена в сборку без
зависимостей от Meta SDK, чтобы основная часть работы отлаживалась в Editor,
а не итерациями через Link и билды.

## Структура сборок (assembly definitions)

| Сборка | Содержит | Зависит от Meta SDK |
|---|---|---|
| `RuneWorkbench.Core` | Data Layer, OrderManager, ScoreManager, CraftingValidator, Dollar-1 | **нет** |
| `RuneWorkbench.MR` | IngredientSpawner (MRUK), hand tracking, ввод траектории, Depth API | да |
| `RuneWorkbench.Editor` | RuneRecorder и прочие editor-утилиты | нет |
| `RuneWorkbench.Tests.EditMode` | юнит-тесты логики и распознавания | нет |

## Версионирование

| Инструмент | Зачем |
|---|---|
| Git | базовый контроль версий |
| **Git LFS** | обязателен — без него бинарные ассеты Unity (текстуры, модели, звук) раздувают репозиторий |

Файлы под LFS: `*.psd *.png *.fbx *.mp4 *.wav *.mp3 *.tga *.unitypackage`

## Чеклист настройки окружения

1. Unity 6 (6000.6.0f1), шаблон **Universal 3D** (URP) — выполнено
2. Player Settings → Android: Min API 29, IL2CPP, ARM64, Linear — выполнено
3. `Packages/manifest.json` → scoped registry Meta — выполнено
4. Пакеты Meta XR прописаны в `manifest.json` — Unity ставит их при открытии проекта
5. Project Settings → XR Plug-in Management → Android → **OpenXR** + Meta XR feature set
6. Meta XR Project Setup Tool → применить все рекомендации
7. Meta Quest Developer Hub — Developer Mode на устройстве, Quest Link для Play Mode

## Почему именно этот стек (для обоснования в курсовой)

- **Quest 3** — единственный доступный consumer-шлем с полноценным цветным passthrough и Depth API одновременно, что и делает возможным настоящий MR (а не просто AR-оверлей)
- **Unity 6 + OpenXR** — актуальный поддерживаемый путь: Meta XR SDK v74+ работает через OpenXR, а Oculus XR Plugin (и связка с Unity 2022 LTS) объявлен устаревшим, то есть выбор 2022.3 означал бы старт проекта на закрывающейся ветке
- **URP** — компромисс между визуальным качеством и производительностью мобильного чипа Quest
- **Dollar-1** — простой, хорошо документированный алгоритм; даёт материал для содержательной исследовательской главы (точность/порог распознавания) без избыточной сложности реализации
