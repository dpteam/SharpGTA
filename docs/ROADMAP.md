# Дорожная карта и честный статус

Этот документ отвечает на два вопроса: **что уже работает** и **что делаем дальше**. Детали реализации, layout'ы форматов и все измеренные числа по подсистемам живут в [ARCHITECTURE.md](ARCHITECTURE.md) и [REAL-ASSETS.md](REAL-ASSETS.md); здесь — статус, короткие подтверждения и следующие шаги.

## Как читать

Легенда:

- `[x]` — работает и покрыто synthetic tests.
- `[~]` — есть узкая, но работающая основа; полной совместимости нет.
- `[ ]` — не реализовано.

Правила честности:

- Наличие исходного референса (re3/reVC/librw) **не** отмечает пункт как выполненный.
- Значения «проверено на данных» — это измерения на двух локальных деревьях из `refs/`, а не обещание одинаковых чисел для любого retail-издания. Подробности и границы — в [REAL-ASSETS.md](REAL-ASSETS.md).
- Headless — основной сценарий разработки: simulation core не создаёт окно, GPU, звук и не меняет current directory.

## Оглавление этапов

1. [Этап 0. Фундамент и headless-цикл](#этап-0-фундамент-и-headless-цикл)
2. [Этап 1. Данные, форматы и анимации](#этап-1-данные-форматы-и-анимации)
3. [Этап 2. Streaming и simulation world](#этап-2-streaming-и-simulation-world)
4. [Этап 3. Gameplay III/VC](#этап-3-gameplay-iiivc)
5. [Этап 4. Presentation и Windows XP](#этап-4-presentation-и-windows-xp)
6. [Этап 5. Hardening и расширения](#этап-5-hardening-и-расширения)
7. [Следующий конкретный шаг](#следующий-конкретный-шаг)

## Общая картина

| Этап | Цель | Состояние | Ключевой риск |
|---|---|---|---|
| 0. Фундамент | Воспроизводимая managed-сборка, детерминированный headless-цикл, независимые профили III/VC | `[x]` | Незаметный дрейф C# 4 / `net40` при добавлении кода |
| 1. Данные и анимации | Читать все реальные форматы и играть клипы на настоящих скелетах | `[~]` | Неизвестные варианты ассетов (native geometry, PAL4/DXT2/DXT4, PS2) |
| 2. Streaming и мир | Секторный мир, пулы, path graph, детерминированный трафик | `[~]` | Нет `CPhysical` и полного `CStreaming`, поэтому трафик держится на эвристиках |
| 3. Gameplay | Игрок, камера, оружие, транспорт, скрипты, миссии | `[~]` | SCM VM и save-схемы III/VC нельзя объединить |
| 4. Presentation | D3D9/Win32 на XP SP3 без D3DX, frontend, звук | `[~]` | Живой XP VM smoke ещё не делался; device-loss recovery отсутствует |
| 5. Hardening | XP-проверка, fuzz, soak, multiplayer, межигровые ресурсы, SA | `[ ]` | Объём работ и лицензионные границы референсов |

---

## Этап 0. Фундамент и headless-цикл

Цель: одна solution, две runtime-цели (поставка `net40`, тесты `net9.0`), детерминированный runtime и полностью независимые профили игр.

### Сделано

- [x] SDK solution на C# 4: `net40` как shipping target, `net9.0` — второй runtime для тех же исходников и тестов.
- [x] Ноль сторонних runtime-зависимостей; единственный пакет — compile-only targeting pack.
- [x] Единый брендинг через `Directory.Build.props` и generated `Branding.g.cs`.
- [x] Git-репозиторий с root-каталогом `refs/` в `.gitignore`, локальный author `SharpGTA Agent`.
- [x] Read-only FS под root, invariant tokenizer и little-endian readers с bounds checks.
- [x] Managed `Vector2`/`Vector3`/`Quaternion`/`Matrix`/bounds без `System.Numerics`.
- [x] PC CodeWarrior RNG (`GtaRandom`), а не `System.Random`.
- [x] Независимые III/VC definitions, лимиты и data schemas — без общего numeric enum.
- [x] Детерминированный 30 Hz runtime, null input/audio/presentation, game clock и `State@N`.
- [x] Собственный test runner без библиотек: synthetic tests на двух runtime, повторяемость headless.

### Осталось

- [ ] Compatibility wall-clock timer как отдельный компонент (этап 2).
- [ ] Проверка на живом Windows XP SP3 / .NET 4.0 (этап 5).

---

## Этап 1. Данные, форматы и анимации

Цель: прочитать **все** реальные ресурсы обеих игр, превратить их в typed DTO и научиться играть анимации на настоящих скелетах.

### 1.1 Каталоги, текст и таблицы

- [x] IMG/DIR: directory, multi-image catalog, чтение по секторам без загрузки всего образа.
- [x] GXT: main `TKEY`/`TDAT` обеих игр и VC `TABL` mission tables как raw code units.
- [x] `DEFAULT.DAT` + main DAT в исходном порядке; `IDE`, `IPL`, `COLFILE`, `CDIMAGE` поддержаны.
- [x] `OBJECT.DAT` (11 колонок, комментарии, `*`-sentinel) — на реальных данных 167 моделей в III и 326 в VC.
- [~] IDE/IPL: `objs`/`tobj`/`cars`/`peds`/`weap`/`inst` и их порядок; zones/cull/occl/paths уже typed.
- [ ] `2dfx`/`pick` пока сохраняются как raw sections.

Не реализованные директивы выводятся как warnings, а не имитируются: III — `TEXDICTION`, `SPLASH`, `MODELFILE`; VC — `TEXDICTION`, `MODELFILE`, `SPLASH`.

### 1.2 Collision и статический мир

- [x] Legacy COLL reader: sphere/box/triangle queries в локальном пространстве и вертикальный ground query.
- [x] COLL line-сегменты участвуют в `QueryRay` как тонкая капсула (10 см), нормаль — перпендикуляр к сегменту, sliding работает; ground query линии пропускает; `--coll-lines`/`--query-ray` для диагностики. На реальных III/VC линий в картах нет (0 сегментов), поэтому это расширение под моды.
- [x] Model registry, static IPL world, sector broad phase и ограниченная диагностика.
- [x] VC читает 30 COLL-ресурсов из IMG синхронно до первого IPL, как начальный `CColStore`.
- [ ] Bounds-based streaming/eviction collision и отдельные модули III level / VC slot collision.

### 1.3 DFF и TXD

- [x] RenderWare chunk inventory с проверкой границ.
- [x] Static non-native DFF: Clump/FrameList/GeometryList/Atomic, geometry/morph, материалы, BinMesh list/strip.
- [x] Multi-clump файлы и известные retail-расхождения длин parent'ов (count-driven parsing).
- [x] HAnim, old/split Skin и MatFX (включая embedded textures) читаются на всех реальных DFF.
- [x] PC D3D8 TXD: словари, palettes, mip levels, RGBA decode реальных uncompressed/DXT1/DXT3.
- [x] DXT5 покрыт synthetic tests; PS2 rasters пропускаются явно, а не выдаются за PC decode.
- [ ] Оставшиеся DFF plugins/native branches и PAL4/DXT2/DXT4/PS2 decoders — только когда появятся samples.

Проверено на данных (детали — [REAL-ASSETS.md](REAL-ASSETS.md)):

| Что | GTA III | GTA Vice City |
|---|---:|---:|
| DFF entries просканировано | 3138 (из них 4 empty placeholder'а) | 4617 |
| Nonempty DFF / failed | 3134 / 0 | 4617 / 0 |
| Decoded clumps / geometries | 3220 / 6845 | 4617 / 6510 |
| Decoded triangles | 1 012 392 | 2 211 176 |
| Skin (всего) / old / split | 18 / 18 / 0 | 275 / 161 / 114 |
| HAnim / MatFX materials | 360 / 10 | 23 884 / 2960 |
| TXD entries / failed | 718 / 0 | 1368 / 0 |
| D3D8 textures / mip levels | 7686 / 7686 | 12 023 / 18 451 |
| Pixels decoded | 82 338 816 | 334 757 867 |
| Uncompressed / DXT1 / DXT3 | 7686 / 0 / 0 | 28 / 10 846 / 1149 |
| PS2 rasters skipped | 137 | 0 |

Empty placeholders III — `plaster.dff`, `g.dff`, `stu_man.dff`, `stu_wom.dff`; это нулевые записи, а не malformed модели.

### 1.4 IFP: чтение пакетов

- [x] `ANLF`/`ANPK` → `INFO`/`NAME`/`DGAN`/`CPAN`/`ANIM` → `KR00`/`KRT0`/`KRTS`, как `CAnimManager::LoadAnimFile`.
- [x] Сопряжение кватернионов, перевод абсолютных времён в дельты, снятие flips, scale игнорируется.
- [x] `--ifp`, `--ifp-animation`, `--ifp-model`/`--ifp-time`, `--ifp-entry NAME`, `--ifp-scan`.
- [x] `--ifp-entry`/`--ifp-scan` читают записи из загруженных IMG по границам секторов DIR и называют сломанную запись.
- [ ] Camera-треки в отдельных `.anm` — другой формат и не читаются.

Проверено на данных:

| Что | GTA III | GTA Vice City |
|---|---:|---:|
| `ANIM/ped.ifp`: анимации / последовательности / кадры | 236 / 3746 / 84 851 | 234 / 5031 / 87 546 |
| `ped.ifp`: sequences с translation / scale | 239 / 8 | 171 / 110 |
| `ped.ifp`: самая длинная анимация | 5 s | 12.167 s |
| `ANIM/cuts.img`: IFP-пакетов | 80 | 76 |
| `cuts.img`: анимации / последовательности / кадры | 228 / 2996 / 1 845 331 | 371 / 10 798 / 5 321 665 |
| `cuts.img`: самая длинная анимация | 106.7 s | 160.1 s |
| `cuts.img`: failed / empty | 0 / 0 | 0 / 0 |
| IFP внутри `MODELS/GTA3.IMG` | 0 | 28 (176 анимаций, 9.1 s) |

`--img MODELS/GTA3.IMG --img ANIM/cuts.img --ifp-scan` даёт для VC 104 файла / 547 анимаций / 14 527 последовательностей / 5 393 399 кадров, для III — те же 80 пакетов.

### 1.5 Анимации: сэмплирование, скиннинг, playback

- [x] `AnimationSampler` повторяет `CAnimBlendNode::FindKeyFrame`/`Update`: шаг по дельтам, slerp, clamp в конце, `SampleLooping` по длине.
- [x] `AnimationBinding` привязывает последовательности к кадрам DFF по имени кадра или ped bone tag из `GameDefinition.PedBones`.
- [x] Поза применяется как `FrameUpdateCallBack`: поворот заменяет rest, translation складывается с rest-позицией.
- [x] CPU-скиннинг `SkinDeformer`/`SkinBinding`: матрица кости `inverseBind * boneWorld` в пространстве кадра атомика.
- [x] Кость садится на кадр по HAnim node id (`HIERNODEID`), имя из `IPedBoneTable` — фолбэк, без таблицы — по bind-матрицам.
- [x] Оба Skin-layout'а хранят инверсию bind-матрицы; саму bind-матрицу хранит только legacy Atomic Skin.
- [x] `AnimationPlayer`: часы клипа (double-аккумулятор, speed, looping, `Finished`), пересэмплирование позы на каждом шаге.
- [x] Velocity extraction: `CycleDisplacement`/`CycleSpeed` (mover за цикл) и `Velocity` (дельта между тиками с компенсацией петли).
- [x] `ActorAnimationModule` (`--animate-actors`): клип на DFF-скелете педа, скорость из mover'а, часы `actorSpeed / clipSpeed`, поза в state hash.
- [x] `ActorsSource`/`Sync` переносят клип на заменяемых актёров при `--recycle` (`adopted=`/`released=`).
- [x] `AnimationBlend` (`--ifp-blend`): 1..N плееров с весами, сумма кватернионов с учётом полушария и нормализация.
- [ ] Анимации на актёрах в D3D9 preview и crossfade по времени (`blendDelta`).
- [ ] Подключение бленда к `ActorAnimationModule` (blending/partial weights на актёрах).
- [ ] GPU-скиннинг.

Проверено на данных:

| Что | GTA III | GTA Vice City |
|---|---:|---:|
| Поза `t=0.4`: кадры / bound / `maxShift` | 17 / 16 / 0.802 | 25 / 22 / 1.739 |
| Скин на реальном педе: `bindDelta` / `maxDelta` | 0 / 0 | 0 / 1.001 (split), 1.058 (old) |
| `SkinBinding.Bind` по всем скинам: `bindDelta` | 0 на 18 скинах | 0 на 275 скинах (164 old + 111 split) |
| `unsupported` скинов | 0 | 0 |
| Playback 30 Hz: `wraps` / `maxStep` / `loopGap` | 2 / 1.549 / 1.567 | 2 / 0.112 / 0 |
| Mover `speed` (walk / run) | 1.306 / 5.86 u/s (≈4.7 / ≈21 км/ч) | 0 (in-place) |
| `travelled` за 120 тиков (4 педа) | 20.89 (из клипа) vs 160 (константа 10) | сохраняется заданная скорость |
| Blend `WALK_civi`+`run_civi`, `maxShift` при w=0/0.5/1 | 0 / 1.4778 / 2.8765 | те же клипы просканированы |
| Animated recycling (3 педа, 1200 тиков) | 1 recycled, adopted=1 released=1 | — |

Числа интерпретируются буквально: `loopGap=1.567` у III `walk_civi` — это локомоционный mover, который в оригинале снимает velocity extraction, а не ошибка чтения; `bindDelta=0` — самопроверка, что bind-поза возвращает исходные вершины.

### 1.6 Модели, draw distance и LOD

- [x] Static model draw distance и оригинальный suffix-after-three LOD pair (`LODerind02` ↔ `dinerind02`).
- [x] Handoff между detailed и LOD идёт по near distance non-LOD модели; оба одновременно не рисуются.
- [x] Timed (`tobj`) модели участвуют в LOD-парах и draw distance так же, как обычные (`IsSimple()` включает `MITYPE_TIME`).
- [ ] Dynamic/entity LOD (см. этап 2).

### Осталось по этапу

- [ ] Анимации в preview, crossfade, blending на актёрах (см. 1.5).
- [ ] Typed `2dfx`/`pick`, handling/object/surface/pedstats/weapon/timecycle/water configs.
- [ ] SCM VM с отдельными numeric opcode tables III/VC.
- [ ] Golden manifests и запросы для retail variants; bounds-based streaming/eviction.
- [ ] Полный path graph preparation (см. этап 2).

---

## Этап 2. Streaming и simulation world

Цель: превратить прочитанные данные в живой, детерминированный мир — сектора, пулы, стриминг и сеть путей с трафиком.

### 2.1 Streaming slots и async I/O

- [~] `StreamingPool`: `NotLoaded`/`InQueue`/`Loaded`/`Failed`, refcount, priority/FIFO, pin/unpin, LRU eviction, `Deferred`.
- [~] Два пула в world host: модели (default 512, `--stream-budget`) и TXD (default 96, `--txd-budget`).
- [~] `AsyncByteCache`: два background channel'а только читают bytes, decode и mutation мира — на simulation thread.
- [~] Byte-бюджет LRU (`--byte-budget`, default 64 MiB), prefetch-кольцо, `WaitFor` защищает ожидаемые bytes.
- [ ] Полный `CStreaming` lifecycle и channel states; IDE/IPL/COL/IMG и gameplay streaming пока синхронны.

### 2.2 Мир, пулы и сектора

- [x] `EntityPool<T>` с оригинальным `CPool` handle encoding (index<<8 | 7-bit generation | free flag) и wrap-around.
- [x] `TimeObjectController`: IDE `tobj` живут в пуле по `Runtime.GameClock`, окно видимости с эксклюзивным концом и переходом через полночь.
- [x] `_nt`/`_dy` пары резолвятся по имени, как `CTimeModelInfo::FindOtherTimeModel`; `--time H`.
- [x] Сетка `CWorld`: 100×100 секторов по 40 units от −2000, main-лист в middle-секторе, overlap в остальных.
- [x] Дедупликация scan code; `QuerySectors` + `--verify-sectors` (сверка с linear scan, `missing`/`extra`).
- [x] Классификация placements как `CFileLoader::LoadObjectInstance`: `OBJECT.DAT` → dummy, path-модель → treadable, остальные → building.
- [x] `WorldEntity` как общий base для `StaticInstance` и `DynamicEntity`, handle'ы per-pool.
- [x] `DynamicEntityModule`: линейное движение, перенос между секторами, `IStateSerializable` и участие в `ComputeStateHash`.
- [~] Dynamic entities рисуются в preview (`--spawn`) теми же streamed model/TXD slots.
- [x] `ObjectPhysicsModule` (`--object-physics`, `--spawn-at`): вертикаль как `CPhysical::ApplyGravity`, приземление на COLL с покоем без дребезга, `noGround` над пустотой, состояние в `ComputeStateHash`.
- [ ] `CPhysical`, collision response, moving entities, vertical line/LOS: горизонтальных коллизий, трения, отскока и реакции на другие entity у objects нет.
- [ ] Dynamic/entity LOD и gameplay streaming.

Проверено на данных — пулы заполняются без overflow и с той же классификацией, что в оригинале:

| Пул | GTA III | GTA Vice City |
|---|---|---|
| buildings | 5140/5500 | 6778/7000 |
| dummies | 2336/2802 | 2336/2340 |
| treadables | 1213/1214 | 0/1 |
| objects | 0/450 | 0/460 |
| rejected | 0 | 0 |

Вертикальная физика objects (`--object-physics`, 120 тиков): III `--spawn-at 812 -900 40` — 3/3 приземлились, падение 30.4 unit, `airborne=0 airborne_ticks≈52` на объект, `maxPenetration=0`; VC `--spawn-at -864 -575 30` — 5/5 приземлились, падение 20.1 unit, `airborne=0`, `maxPenetration=0`. На дефолтной линии спавна III (`-900…-884`) часть точек вообще без COLL (обрыв в воду): там `noGround`, падение до safety floor.

### 2.3 Path graph

- [x] Тайл на пару (path-блок, placement), поэтому `TileCount` не равен `m_numMapObjects`.
- [x] Узлы — только intern-слоты (`type 2`), как `m_pathNodes`; extern'ы (`type 1`) — границы тайла.
- [x] Связи внутри тайла симметричны по двустороннему предикату `next`; `danglingNext`/`selfNext` не выдумываются.
- [x] Extern-пары ближе 1 unit схлопываются в межтайловые связи; `--path-merge-distance R` показывает divergence.
- [x] Компоненты связности как `CountFloodFillGroups` (`GroupId`), `singles` и `largest` в `Path-Groups:`.
- [x] `LinkDistance` и ped-флаг `LinkCrossesRoad` (как `m_distances`/`m_connectionFlags`).
- [x] `CCarPathLink`: `LinkDirection`, `LinkMidpoint`, `LinkLeftLanes`/`LinkRightLanes` с наследованием и fallback 1/1.
- [x] Dead-end флаги car-узлов: узел с менее чем двумя живыми соседями, проход до стабилизации.
- [x] `TryFindNearestNode` с оригинальной метрикой `|dx|+|dy|+3|dz|` и строгим лимитом.
- [x] `TryFindRoute` — Dijkstra по `LinkDistance` с детерминированным tie-break по индексу узла.
- [x] `PathGraphVerifier` (`--verify-paths`): симметрия, self-links, длинные связи, метки компонент, nearest round-trip.
- [x] `--path-overlay` и `--path-route` в D3D9 preview — единственный способ увидеть сеть и маршрут глазами.

Проверено на данных:

| Что | GTA III | GTA Vice City |
|---|---:|---:|
| Path groups / узлы в исходных данных | 870 / 10 440 | 1957 / 23 484 |
| Тайлы / узлы (car / ped / water) | 2163 / 4947 (1971 / 2976 / 0) | 1957 / 9642 (2973 / 6291 / 378) |
| Записи симметричных связей | 10 272 | 20 350 |
| Межтайловые переходы / непарные extern'ы | 3200 / 325 | 2456 / 178 |
| Extern-слоты / пустые слоты | 6726 / 14 691 | 5090 / 8752 |
| `CCarPathLink` / lane fallback | 2079 / 4 | 3064 / 4 |
| Связи с `bCrossesRoad` | 512 | 36 |
| Компоненты (car / ped / water) | 109 (3 / 106 / 0) | 42 (4 / 32 / 6) |
| Одиночные компоненты / крупнейшая | 20 / 1967 | 0 / 5102 |
| Dead-end car-узлы | 158 из 1971 | 199 из 2973 |
| Аудит `--verify-paths` | consistent, максимум 186.61 | consistent, 26 длинных water-связей, максимум 329.02 |
| Маршрут (`--query-path-route`) | 26 hops / 728.49 unit | 282 hops / 4847.98 unit |
| Полосы (max left/right) | 2 / 2 (573 one-way, 1209 multi-lane) | 3 / 3 (629 one-way, 231 multi-lane) |

`--path-merge-distance` на III ведёт себя как положено faithful-порогу: 1 → 109 компонент, 2 → 107, 3 → 281, 5 → 289, 10 → 480 (расширение порога склеивает чужие линии).

### 2.4 Трафик: follower, светофоры, население

- [x] `PathFollowerModule` ведёт и машины (car-узлы), и пешеходов (ped-узлы): постоянная скорость, heading из отрезка, перепланирование маршрута.
- [x] Модель по умолчанию — первый реальный рекорд вида; `null`-модель (id 0) пропускается.
- [x] `CarLanes`: `LANE_WIDTH = 5` и `CCarPathLink::OneWayLaneOffset`, смещение со знаком движения, полоса `handle % lanes`.
- [x] `TrafficLights`: обе фазы `LightForCars1/2` (16-секундный цикл) и `FindTrafficLightType` (коридоры 60–150° и 240–330°).
- [x] Скан светофоров живёт в game-модулях (`GameDefinition.ScanTrafficLights`): III — полоса перед светофором, VC — пересечение оси с парой узлов.
- [x] `ObeyTrafficLights`: остановка на стоп-линии в 8 unit перед серединой связи, условие `directionFlag == (owner != toNode)`.
- [x] `VehicleGap` (6 unit) заменяет коллизии: зазор до лидера на том же направленном сегменте и в той же полосе.
- [x] Пешеходные переходы: `pedLinks` с `bTrafficLight`, `PhasePeds` 12 s / 5 s / 1 s, ожидание на узле перед переходом.
- [x] `TrafficPopulationModule` (`--recycle`): деспавн отслужившего actor'а и спавн замены на следующем узле, детерминированный round-robin.
- [ ] `CPathFind::FindPath` (bucket queue), `CCarCtrl`, плотность по зонам, спавн вокруг игрока, случайный выбор полосы.
- [ ] Перестроения в узлах, анимация на актёрах в preview и настоящие коллизии `CPhysical`.

Проверено на данных:

| Что | GTA III | GTA Vice City |
|---|---:|---:|
| Светофоры → помеченные связи (фаза 1 / фаза 2 / с флагом) | 333 → 313 (161 / 152 / 172) | 271 → 271 (155 / 116 / 140) |
| Ped-переходы с флагом (`pedLinks`) | 402 | 20 |
| `holds` на светофорах (8 / 4 машины, 3000 тиков) | 3177 | 1936 |
| `holds` с `VehicleGap` (10 / 20 машин, 3000 тиков) | 4898 (completed 7) | 19 555 (completed 6, 26 на 6000 тиках) |
| Ожидание пешеходов (60 / 140 педов) | 491 (1200 тиков) / 6953 (3000 тиков) | 0 — маршруты не доходят до помеченного перехода |
| Спавн actors (`--spawn-cars 2 --spawn-peds 3`, 120 тиков) | 5 actors, `landstal`/`cop`, travelled 73.77 | 5 actors, `landstal`/`cop`, travelled 114 |
| Рециклинг (`--spawn-cars 3 --recycle`, 3000 тиков) | spawned=despawned=recycled=12, 11 991 unit | 13, 11 992.68 unit |
| Ground delta машин (preview / full map) | +0.46 max / −19.8 min (многоуровневые дороги) | −0.72 max / −0.29 avg |
| Ground delta после lane offsets (`--spawn-cars 6`, 1200 тиков) | +0.309 max / −17.9 min | +0.115 max / −0.184 min |

`deltaMin=−19.8` — это эстакады и туннели, где `QueryVertical` находит верхнюю поверхность; `test-world` поэтому ограничивает только положительную дельту (`deltaMax <= 1`).

### 2.5 Детерминизм мира

- [ ] Canonical world snapshot, стабильная итерация/ID, replay и divergence dumps.
- [ ] Wall-clock compatibility timer в дополнение к deterministic driver; replay/pause profiles.

---

## Этап 3. Gameplay III/VC

Цель: довести фундамент до играбельного персонажа, камеры, транспорта и скриптов.

### 3.1 Движение персонажа

- [~] `CharacterMoveModule`: `InputFrame` → скорость, `StaticWorld.QueryRay` по COLL и три зонда на высоте груди дают упор и скольжение.
- [~] Вертикаль как `CPhysical::ApplyGravity`: `GRAVITY = 0.008`, скорость в единицах 50 Гц, `IsGrounded` и настоящее падение с края.
- [~] Тело — два кольца по три луча (0.45 и грудь 1.0): бордюр перешагивается, стенка 0.6 блокирует.
- [~] Другие актёры — цилиндры (`ActorLimit`, 0.4 пед / 1.2 машина); столкновение одностороннее — упор без толчка.
- [x] `--walk X Y Z DX DY SPEED` в headless и `--play` в preview (WASD относительно камеры, третье лицо, укорачивание выноса по `QueryRay`, RMB — орбита).
- [ ] Наклон круче ~45° читается как стена; нет транспорта как тела и swept-объёма.
- [ ] Анимации на персонаже в preview (клип читается и сэмплируется, но не играет в кадре).

Проверено на данных:

| Проба | Результат |
|---|---|
| III `--walk 812 -936 36 1 0 3`, 120 тиков | `hits=57 travelled=11.9`, остановило ограждение |
| То же с двухкольцевым телом | `hits=83 travelled=11.85`, то же ограждение |
| То же с actor collision | `hits=166 travelled=11.85`, то же ограждение |
| III `--walk 812 -900 10 0 1 3`, 90 тиков (наклон) | 0 hits / 9 unit, z 9.50 → 10.40 |
| III `--walk 812 -900 60 0 1 3`, 10 / 60 тиков (падение) | 0 hits, z 58.78 → 19.33 |
| VC `--walk -864 -575 10 1 0 3`, 200 тиков | 0 hits / 20 unit, z = 9.8875 |
| `--play` с удержанием W | `World-Play: model=cop`, `World-Play-Final: hits=0 travelled=0.53` |

### 3.2 Остальной gameplay

- [ ] Камера (gameplay), game logic, миссии/скрипты, pickups/garages/restart/weather/water.
- [ ] III specifics: MLO, subway, cull-zones; VC specifics: interiors, ropes, attractors, set pieces, stinger.
- [ ] Отдельные save schemas III и VC + retail compatibility tests; C++ pointers/struct images не копировать.
- [ ] Полные gameplay parity scenarios на оригинальных данных, а не только smoke tests.

---

## Этап 4. Presentation и Windows XP

Цель: рисовать и управлять игрой на целевом окружении без D3DX, сторонних DLL и внешних шрифтов.

### 4.1 Host и renderer

- [~] Win32 window/input host: Unicode-окно, message loop, mouse/keyboard работают в III frontend; общий presentation host не завершён.
- [x] Managed mesh/material/texture DTO, DFF converter, lazy texture cache и `NullRenderer` с `--render-preview` — без native APIs.
- [~] D3D9 COM interop без D3DX/D3DCompiler: vtable/HRESULT/layout/import tests, fixed-function triangle/UI quads.
- [~] Static 3D meshes через managed-pool vertex/index buffers и `DrawIndexedPrimitive` с оригинальными shared vertices/indices.
- [~] Managed A8R8G8B8 textures, alpha-blended quads/glyphs, directional light, D24S8.
- [~] Explicit `Reset`, ownership COM/surfaces, managed x86/x64 ABI tests, lockable back-buffer readback и BMP до `Present`.
- [~] World preview: streamed DFF/TXD slots, material из IDE TXD своей модели → `TXD.IMG` → loose → `GENERIC.TXD`.
- [~] Model draw distance, suffix LOD handoff, timed `tobj` видимость по `GameClock`, free-fly camera и COLL query.
- [ ] Shaders/state cache и автоматическое device-loss recovery.
- [ ] Dynamic render passes для peds/vehicles, HUD и полный игровой renderer.
- [~] Animated actors: `--animate-ped CLIP` (и `--game vc`, `--start X Y Z`) играет `ANIM/ped.ifp` на первом заспавненном педе или `--play`-игроке. Жёсткая иерархия (все III педы) получает позу из `frameWorld[atomic.FrameIndex]` без записи в GPU (`World-Skin: mode=rigid uploads=0`, `poseDelta` доказывает сдвиг). Скиновый пед деформируется `SkinDeformer` и переписывает приватный managed vertex buffer каждый кадр (`renderer.TryUpdateMesh` → `D3D9Device.UpdateModelMeshVertices`, lock без `DISCARD`, pool managed): VC split `FIREMAN.DFF` — `uploadedVertices=855/кадр`, old-skin `male01` — 941/кадр, `bindDelta=0` у обоих. Клип root-locked (III `walk_civi` уезжает на 1.567 unit за цикл), placement скиннинга — `restFrameWorld[HierarchyParent] * entityTransform`, rigid-атомики перезапрашиваются каждый кадр (пул может вытеснить модель). `--recycle` с анимацией запрещён.
- [x] Лифт актёров по origin модели: позиция entity — точка контакта с землёй, а origin DFF выше, поэтому `-min.Z` bounds'а (`cop` 0.995, `landstal` 1.154, VC `fireman` 0.227, `male01` 0.198) применяется через `BuildVisibleEntities` `placementResolver` только к `Ped`/`Vehicle`; статические IPL-инстансы и динамические objects не двигаются, `World-Actor-Lift:` печатает значения.
- [ ] Blending нескольких клипов на актёрах (`AnimationBlend` уже есть в Core), GPU-скиннинг шейдерами, crossfade по времени.

### 4.2 Frontend, launcher, звук, поставка

- [~] MSHTML Launcher (WinForms/`WebBrowser`, embedded HTML/CSS/ES5, `sharpgta://` bridge) — без WebView2, CDN и HTTP server.
- [~] III frontend: Start/Options/Exit, подтверждения, слайдеры, переключатели, 5 языков, разрешение, VSync/frame limiter и темы на оригинальных `MENU.TXD`/`FONTS.TXD`/GXT.
- [~] Общий `FrontendPreferencesState` для launcher и меню; state в `%LOCALAPPDATA%\SharpGTA\launcher.ini` или `<EXE>\user` при `portable.txt`.
- [~] `New Game → Yes` открывает явно названный static world preview, а не gameplay; save/load честно сообщает об отсутствующих профилях.
- [ ] VC frontend (сейчас VC выбирается только как профиль данных, меню III не подменяется).
- [ ] Audio decoding/mixing и XP-compatible backend; `NullAudio` остаётся для simulation tests.
- [ ] Installer/packaging без сторонних DLL; оригинальные ассеты остаются у пользователя.

---

## Этап 5. Hardening и расширения

- [ ] Windows XP SP3 x86 + .NET Framework 4.0 live VM: текущие проверки идут на современной Windows/.NET 4.8 и XP не заменяют.
- [ ] Real-asset long soak, fuzz на malformed/truncated данных, low-memory и slow-I/O tests.
- [ ] Multiplayer по [IDEAS.md](../IDEAS.md): snapshots/server authority/dedicated, затем late join/prediction/master/relay.
- [ ] Межигровая загрузка ресурсов по [RESOURCE-COMPATIBILITY.md](RESOURCE-COMPATIBILITY.md): semantic manifests, shared packs, staging/rollback, offline map conversion, запрет слепого смешивания raw IDs/SCM/saves.
- [ ] GTA SA — только после стабильных III/VC и пересмотра готовности референсов; сейчас не начат.

---

## Следующий конкретный шаг

- **Анимации** — довести клипы до кадра: playback на актёрах в D3D9 preview, crossfade по времени (`blendDelta`) и подключение `AnimationBlend` к `ActorAnimationModule`.
- **Мир** — `CPhysical` (collision response, вертикальный line/LOS) вместо `VehicleGap` и дистанционных эвристик, затем динамический LOD и gameplay streaming.
- **Gameplay** — SCM VM с отдельными numeric opcode tables III/VC и VC frontend profile; без них ни миссии, ни второй город не считаются подключёнными.
- **Проверка** — живой Windows XP SP3 + .NET Framework 4.0 smoke, потому что современная Windows и статические проверки его не заменяют.