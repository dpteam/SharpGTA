<p align="center"><img src="docs/logo.svg" alt="SharpGTA" width="300"></p>

# SharpGTA

<p align="center">Управляемый движок GTA III и Vice City на C# — с нуля, без сторонних runtime-библиотек.</p>

<p align="center"><a href="https://github.com/dpteam/SharpGTA/actions/workflows/ci.yml"><img src="https://github.com/dpteam/SharpGTA/actions/workflows/ci.yml/badge.svg" alt="CI"></a></p>

**Навигация:** [Что это](#что-это) · [Статус](#статус) · [Требования](#требования) · [Быстрый старт](#быстрый-старт) · [Что уже работает](#что-уже-работает) · [Чего пока нет](#чего-пока-нет) · [Подробности](#подробности) · [Проверки](#проверки) · [CI](#ci-и-артефакты) · [Структура](#структура-репозитория) · [Документы](#документы) · [Лицензии](#лицензии-и-атрибуции)

## Что это

Движок на C# для данных и игровой логики **GTA III** и **GTA Vice City**. Целевая поставка — **.NET Framework 4.0 / Windows XP SP3**: Win32/D3D9 через P/Invoke и COM, без D3DX, внешних native DLL и сторонних runtime-библиотек.

Исходные игровые ресурсы не входят в репозиторий и должны принадлежать пользователю — для запуска нужна собственная лицензионная копия игры.

Два независимых профиля данных (III и VC) описываются через `GameDefinition`/`DataSchema`, а не через глобальный `#if VC`: raw numeric ID существует только внутри выбранного игрового контекста.

## Статус

**Это рабочий headless-фундамент, а не playable-порт.**

Уже работают: профили III/VC, DAT/IDE/IPL/COLL/IMG/GXT, static non-native DFF с geometry/materials/BinMesh, D3D8 TXD с mipmaps и RGBA decode, HAnim/Skin/MatFX readers, IFP-пакеты анимаций с сэмплированием, CPU-скиннингом, playback и смешиванием клипов, статические IPL-объекты и COLL-запросы (sphere/box/triangle и line-сегменты как тонкие препятствия), path graph с трафиком, движением персонажа и светофорами, MSHTML Launcher, интерактивное меню GTA III и streamed static world preview с draw-distance/LOD на оригинальных данных.

Чего ещё нет: SCM и миссий, динамической физики (`CPhysical`), полноценных педов/транспорта как gameplay-систем, полного игрового renderer, звука, сохранений и VC frontend.

Актуальный статус по этапам и следующие шаги — в [дорожной карте](docs/ROADMAP.md). Детали реализации — в [ARCHITECTURE.md](docs/ARCHITECTURE.md), измерения на реальных данных — в [REAL-ASSETS.md](docs/REAL-ASSETS.md).

## Требования

| Требование | Значение |
|---|---|
| Поставляемый runtime | `.NET Framework 4.0` (`net40`), Windows XP SP3 |
| Язык | C# 4: без `Span`, `MathF`, records, tuples, `HashCode`, default interface methods и новых BCL API |
| SDK для сборки | .NET SDK 9.0.318 или совместимый из `global.json` |
| Второй runtime target | `net9.0` / `net9.0-windows` — только для тех же исходников и тестов |
| Сторонние зависимости | нет; `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 — **только build-time targeting pack** |
| Игровые данные | собственная копия GTA III / Vice City в любом каталоге (`--root`) |
| Headless-first | simulation core не создаёт окно, GPU, звук и не меняет current directory |

Для компиляции `net40` используется `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 — **только build-time targeting pack**, аналогично DPTDOOM2. Его DLL не попадают в поставку; сторонних runtime-библиотек и внешних native DLL нет. Restore использует стандартный источник NuGet, если targeting pack ещё не находится в локальном кэше.

Поставляемая конфигурация — `net40`. `net9.0` / `net9.0-windows` существуют только для быстрого запуска тех же исходников и тестов на современном runtime. Зелёный `net9.0` не считается доказательством совместимости с XP.

## Быстрый старт

### 1. Сборка

```powershell
dotnet build SharpGTA.sln -c Release
# Релизный пакет: artifacts/release/SharpGTA + artifacts/SharpGTA-net40-Windows.zip
powershell -NoProfile -File tools/package-release.ps1
```

### 2. Первый headless-запуск (игровые файлы не нужны)

```powershell
src\SharpGTA.Headless\bin\Release\net40\SharpGTA.Headless.exe --game iii --ticks 90 --state-at 30
src\SharpGTA.Headless\bin\Release\net40\SharpGTA.Headless.exe --game vc --ticks 30
```

Прогон без окна, GPU и звука: детерминированный 30 Hz цикл и диагностический FNV-1a-хеш состояния. Это не криптографический хеш и не сетевой античит.

### 3. Оригинальные данные

```powershell
# --root без других asset-команд подразумевает --standard:
# MODELS/GTA3.IMG + DIR, DATA/DEFAULT.DAT, затем DATA/GTA3.DAT или GTA_VC.DAT.
SharpGTA.Headless.exe --game iii --root "D:\Games\GTA III"
SharpGTA.Headless.exe --game vc --root "D:\Games\GTA Vice City" --verbose

# Отдельные проверки.
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --query-ground 10 20 -5 100
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --query-ray 812 -936 37 1 0 0 --ray-distance 40
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --coll-lines
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --query-zone 812 -936 36 --query-path 0 0 --query-path-nearest 812 -936 36
SharpGTA.Headless.exe --root "D:\Games\GTA III" --gxt TEXT/AMERICAN.GXT --gxt-key MAIN
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --rw-entry PLAYER.DFF
SharpGTA.Headless.exe --root "D:\Games\GTA III" --dff-entry PLAYER.DFF
SharpGTA.Headless.exe --root "D:\Games\GTA III" --dff-scan
SharpGTA.Headless.exe --root "D:\Games\GTA III" --txd-entry PLAYER.TXD
SharpGTA.Headless.exe --root "D:\Games\GTA III" --txd-scan
SharpGTA.Headless.exe --root "D:\Games\GTA III" --ifp ANIM/ped.ifp --ifp-animation walk_civi
SharpGTA.Headless.exe --root "D:\Games\GTA III" --img ANIM/cuts.img --ifp-entry BET.ifp --ifp-animation cs_loot
SharpGTA.Headless.exe --root "D:\Games\GTA III" --img MODELS/GTA3.IMG --img ANIM/cuts.img --ifp-scan
SharpGTA.Headless.exe --root "D:\Games\GTA III" --img MODELS/GTA3.IMG --ifp ANIM/ped.ifp --ifp-animation walk_civi --ifp-model IMG:PLAYER.DFF --ifp-time 0.4 --skin
SharpGTA.Headless.exe --root "D:\Games\GTA Vice City" --img MODELS/GTA3.IMG --ifp ANIM/ped.ifp --ifp-animation WALK_civi --ifp-model IMG:FIREMAN.DFF --ifp-time 0.4 --ifp-blend run_civi --ifp-blend-weight 0.5
SharpGTA.Headless.exe --root "D:\Games\GTA III" --img MODELS/GTA3.IMG --ifp ANIM/ped.ifp --ifp-animation walk_civi --ifp-model IMG:PLAYER.DFF --ifp-play 2.5
SharpGTA.Headless.exe --root "D:\Games\GTA III" --standard --img MODELS/GTA3.IMG --ifp ANIM/ped.ifp --ifp-animation walk_civi --animate-actors --spawn-peds 4 --ticks 120
SharpGTA.Headless.exe --root "D:\Games\GTA III" --img MODELS/GTA3.IMG --dff-entry PLAYER.DFF --render-preview
SharpGTA.Headless.exe --root "D:\Games\GTA III" --dat DATA/CUSTOM.DAT --strict
```

### 4. Launcher и меню III

Самый простой запуск:

```powershell
src\SharpGTA.Launcher\bin\Release\net40\SharpGTA.Launcher.exe
```

Launcher использует системный **MSHTML** (`WebBrowser`), embedded HTML/CSS/ES5 и `sharpgta://` bridge — без WebView2, CDN, HTTP server и внешних DLL. В нём можно выбрать папку игры, язык, разрешение, VSync/frame limiter и тему. Кнопка запуска открывает D3D9 frontend; состояние сохраняется в `%LOCALAPPDATA%\SharpGTA\launcher.ini` либо в `<EXE>/user/`, если рядом есть `portable.txt`.

Внутри меню работают мышь, стрелки, Enter, Esc и Left/Right для настроек. Используются оригинальные `MENU.TXD`, `FONTS.TXD` и GXT. Доступны Start Game/Options/Exit, подтверждения, слайдеры, переключатели, пять языков и смена разрешения. `New Game → Yes` открывает **интерактивный static world preview GTA III**, а не gameplay; save/load по-прежнему сообщает о неподключённых профилях. Vice City выбирается в Launcher как профиль данных, но её интерактивное меню ещё не реализовано и не подменяется III.

Прямой запуск без Launcher:

```powershell
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --menu --game iii --root "D:\Games\GTA III"
# Стартовые настройки и экспорт общего профиля:
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --menu --game iii --root "D:\Games\GTA III" --language 1 --resolution 800x600 --export-settings "%LOCALAPPDATA%\SharpGTA\launcher.ini"
# В следующий раз можно загрузить сохранённый state:
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --menu --import-settings "%LOCALAPPDATA%\SharpGTA\launcher.ini"
```

### 5. Static world preview

```powershell
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --world --game iii --root "D:\Games\GTA III"
```

Управление: `WASD` для движения, `Q/E` для высоты, обзор с RMB, `F` для возврата к исходной точке, `G` для COLL ground query, `Home` для сброса и Esc. Это free-fly camera без player physics, dynamic entities и gameplay streaming.

### 6. Model preview

```powershell
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --model player --game iii --root "D:\Games\GTA III"
```

В model preview работают orbit drag, mouse wheel zoom, стрелки, PgUp/PgDn, Home и Esc. Рендерятся оригинальные frame hierarchy, indices/normals/colors/materials и TXD, с directional light и Z-buffer.

## Что уже работает

- **Данные.** IMG/DIR с секторным чтением, DAT/IDE/IPL, GXT, COLL, OBJECT.DAT, zones/cull/occlusion, path groups обеих игр.
- **Модели и текстуры.** Static non-native DFF (geometry, materials, BinMesh, HAnim, old/split Skin, MatFX) и PC D3D8 TXD со всеми mip levels в RGBA.
- **Анимации.** IFP-пакеты, сэмплирование по скелету, CPU-скиннинг, playback-часы, velocity extraction, смешивание клипов, клип на заспавненных педах.
- **Мир.** Static IPL world, секторная сетка `CWorld`, пулы с оригинальными handle'ами, timed-объекты по игровым часам, dynamic entities.
- **Пути и трафик.** Path graph с компонентами и маршрутами, машины и пешеходы по сети, полосы, светофоры с очередью, рециклинг населения.
- **Движение.** `CharacterMoveModule`: ввод, стены и скольжение по COLL, гравитация и падение с края.
- **Падение objects.** `ObjectPhysicsModule` (`--object-physics`): гравитация `CPhysical::ApplyGravity`, приземление на COLL с покоем и флагом `noGround` над пустотой.
- **Presentation.** MSHTML Launcher, интерактивное меню GTA III на оригинальных ресурсах, D3D9 model/world preview, streaming slots, async доставка байтов, readback/BMP и `Reset`.

## Чего пока нет

- SCM VM, миссии, скрипты, камера gameplay, pickups/garages/restart/weather/water.
- `CPhysical`: настоящая физика, collision response, транспорт как тело, вертикальный line-of-sight (у objects пока есть только вертикаль).
- Полный `CStreaming` lifecycle, gameplay streaming, bounds-based streaming/eviction геометрии и collision.
- Полный игровой renderer: shaders/state cache, HUD, dynamic passes, автоматическое device-loss recovery.
- Звук, save/load профили, installer/packaging.
- VC frontend: VC выбирается только как профиль данных, её меню ещё не реализовано и не подменяется ресурсами III.
- Живой smoke на Windows XP SP3: текущие проверки идут на современной Windows/.NET 4.8.

## Подробности

### Asset-конвейер

- `--rw`/`--rw-entry` показывают только проверенную по границам **инвентаризацию RenderWare chunks**.
- `--dff`/`--dff-entry` декодируют static non-native geometry/materials/BinMesh и HAnim/Skin/MatFX; `--dff-scan` проверяет все DFF entries и отдельно считает empty/malformed и plugin counts.
- `--txd`/`--txd-entry` читают D3D8 dictionaries и декодируют все mip levels в RGBA; `--txd-scan` проверяет каждую TXD entry и все пиксели, отдельно считая unsupported PS2 rasters.
- `--ifp` читает IFP-пакеты анимаций (сопряжение кватернионов, абсолютные времена → дельты, снятие flips).
- `--ifp-entry NAME` делает то же для записи из загруженного IMG (`--img`, repeatable: `MODELS/GTA3.IMG` + `ANIM/cuts.img`); `--ifp-scan` проходит все IFP-записи всех загруженных IMG и печатает `IFP-Scan:` (files/failed/empty/animations/sequences/frames/longest) с `IFP-Scan-Error:` на каждую сломанную запись.
- `--ifp-animation NAME` печатает одну иерархию по имени.
- `--ifp-model PATH|IMG:NAME` с `--ifp-time SECONDS` сэмплирует её на настоящем скелете (шаг по дельтам, slerp/lerp, привязка костей по имени или ped bone tag) и печатает `IFP-Pose:`; `--skin` деформирует скины через `inverseBind * boneWorld` и печатает `IFP-Skin:` с самопроверкой `bindDelta` (split-skin и старые VC/III-скины дают 0, `unsupported=` остаётся только для честно неразрешимых скинов).
- `--ifp-play SECONDS` крутит клип на 30 Hz и печатает `IFP-Play:` с плавностью (`maxStep`), непрерывностью петли (`loopGap`) и скоростью из mover'а (`mover`/`speed`).
- `--ifp-blend CLIP_B` с `--ifp-blend-weight` смешивает два клипа на одном скелете (`IFP-Blend:`).
- `--animate-actors` вешает клип на заспавненных педов: скорость берётся из mover'а, часы клипа синхронизируются с ней, поза идёт в `Path-Animation:` и в state hash.
- Анимации в preview и crossfade по времени пока не подключены.
- `--render-preview` дополнительно проверяет managed mesh/material/texture pipeline через NullRenderer, по-прежнему без GPU/окна.
- `--state-at N` печатает диагностический FNV-1a-хеш состояния (не криптографический хеш и не сетевой античит).
- Полный список опций: `--help`.

### Мир, стриминг и актёры

- Viewer строит оригинальные IPL placements, применяет model draw distance и оригинальный suffix LOD handoff, затем streamed DFF/TXD slots из `GTA3.IMG`/`TXD.IMG`.
- Каждый placement получает handle в пуле своего вида (`building`/`dummy`/`treadable`) по тем же правилам, что оригинал: `OBJECT.DAT`-модели → dummy, path-модели → treadable, остальные → building; `--query-building HANDLE` в headless резолвит handle обратно в placement, а stale handle честно отвечает `stale=true`.
- Gameplay entities (`WorldEntity` → `DynamicEntity`) живут в тех же пулах и том же секторном гриде: `--spawn N` создаёт objects перед камерой, `DynamicEntityModule` двигает их линейно и переносит между секторами детерминированно, а D3D9 preview рисует их теми же streamed model/TXD slots (диагностика `World-Dynamic: spawned/alive/drawn/sectorMoves`).
- `--spawn-cars N` и `--spawn-peds N` ставят actors на сети путей: и машины, и пешеходы ведёт один `PathFollowerModule` (car-узлы для машин, ped-узлы для пешеходов), он же владеет их позицией и перепланирует маршрут в конце, поэтому `--spawn-objects` рядом с ними не создаёт второго интегратора.
- Модель по умолчанию — первый реальный vehicle/ped рекорд: `null`-модель движка (id 0) пропускается, иначе actor ходил бы и считался живым, но никогда не рисовался. Ped DFF в III состоит из двух clump'ов (тело и голова), поэтому render path конвертирует все clump'ы документа, а не только первый.
- С `--recycle` включается `TrafficPopulationModule`: actor, закончивший маршрут, деспавнится из мира и заменяется новым на другом узле, так что население держится на заданном числе (`Path-Traffic: cars=live/target ... spawned/despawned/recycled`).
- В headless у актёров маршрут в 40 hops (до ~2800 unit в III), в D3D9 preview — 6 hops, иначе за короткий прогон ни одна замена не успевает случиться.
- Машина едет по полосе: `CarLanes` берёт `LANE_WIDTH = 5` и `CCarPathLink::OneWayLaneOffset`, смещает актёра в сторону движения, поэтому встречные машины расходятся по разным сторонам линии; полоса выбирается стабильно по handle, без случайных перестроений, и на реальных данных полос бывает до 2 (III) и до 3 (VC) в каждую сторону (`Path-Lanes`).
- На светофорах машины останавливаются: `Path-Lights` показывает, сколько размещённых светофоров реально пометило связи (III 333 → 313 связей, VC 271 → 271), фазы (`LightForCars1/2`, 16 с) идут по симуляционному времени, а `holds=` в `Path-Follow`/`World-Actors-Final` считает actor-тики ожидания.
- За светофором образуется очередь: `VehicleGap` (6 unit) держит зазор до лидера в той же полосе, потому что настоящих коллизий (`CPhysical`) в движке ещё нет.
- Пешеходы тоже ждут: светофоры помечают переходы с `crossesRoad` (`pedLinks` в `Path-Lights`; III 402, VC 20), фаза `PhasePeds` даёт 12 с «не идти» / 5 с «идти» / 1 с мигания, и пешеход стоит на узле перед переходом, но не замирает посреди дороги.
- Инстансы разложены по оригинальной сетке `CWorld` (100×100 секторов по 40 units), кадр берёт кандидатов через `QuerySectors` вместо полного скана мира; `--verify-sectors` сверяет выборку с linear scan и печатает `missing`/`extra`.
- Материалы используют IDE TXD своей модели, затем `GENERIC.TXD` как fallback; чужие одноимённые textures не подставляются.
- Slots имеют refcount/приоритет/LRU/Deferred, а `--stream-budget N`/`--txd-budget N` задают capacities моделей/TXD (defaults 512/96). Нехватка capacity явно оставляет requests в queue и не превращает их в permanent failed models; near LOD используется как fallback, если detailed model недоступен.
- DFF/TXD bytes читают два фоновых канала `IO/AsyncByteCache` с bounded byte LRU (`--byte-budget N` MiB, default 64) и prefetch-кольцом; decode и любая mutation мира выполняются на simulation thread. Первый кадр ждёт доставку, поэтому startup детерминирован, а дальше новый контент может появиться на кадр позже — это честный streaming lag, а не дыра в сцене.
- Timed-объекты IDE (`tobj`) живут в `EntityPool` и создаются/освобождаются по игровым часам: `--time H` задаёт стартовый час (default 12), дальше `Runtime.GameClock` идёт детерминированным 30 Hz driver'ом — одна игровая минута на 30 кадров, не по wall clock. Окно видимости — часы с эксклюзивным концом и переходом через полночь; `_nt`/`_dy` пары резолвятся по имени, как в оригинале. В районе спавна ни одна timed-модель не попадает в радиус preview, поэтому day/night проба проверяет жизненный цикл пула, а не пиксели.

### Движение персонажа

Первый кусок «играбельного» движения — `CharacterMoveModule`:

- `--walk X Y Z DX DY SPEED` спавнит одного педа и ведёт его по вводу, а `StaticWorld.QueryRay` (луч по COLL) плюс три зонда на высоте груди не дают пройти сквозь стену и заставляют скользить вдоль неё.
- COLL line-сегменты тоже работают как препятствие: `RayCast` тестирует сегмент как капсулу радиусом 10 см (`CollisionGeometry.DefaultLineRadius`), нормаль берётся перпендикулярно сегменту, поэтому забор из линий останавливает и отклоняет так же, как box. Ground-запрос линии намеренно пропускает: провод — не пол.
- Вертикаль повторяет `CPhysical::ApplyGravity` (`GRAVITY = 0.008`), поэтому шаг с края — это настоящее падение с приземлением, а не телепорт вниз.
- Тело — два кольца зондов (0.45 и грудь), так что бордюр перешагивается, а низкая стенка 0.6 блокирует.
- Другие актёры — цилиндры (`ActorLimit`): в педа или машину персонаж упрётся, но не толкнёт их — реакция односторонняя, общего решателя ещё нет.
- То же самое в preview под флагом `--play`: WASD задаёт направление относительно камеры, камера третьего лица висит за спиной и укорачивает вынос, если сзади стена (RMB — орбита).
- Это ещё не `CPhysical`: нет step/slope response, столкновений между entity и анимации персонажа.

### Физика objects

`--spawn-objects N` ставит объекты на фиксированную линию, `--spawn-at X Y Z` задаёт её начало, а `--object-physics` включает вертикальную физику (`ObjectPhysicsModule`):

- Каждый тик объект теряет `GRAVITY * timeStep` вертикальной скорости (те же единицы 50 Гц, что у `CharacterMoveModule`), двигается на `speed * timeStep` и приземляется на статический COLL под текущими X/Y через `StaticWorld.QueryVertical`.
- Посадка без отскока: скорость ниже порога и зазор меньше 0.02 unit → `grounded`, скорость ровно 0, поэтому объект не дребезжит и не тонет (`maxPenetration=0`).
- Вертикаль принадлежит модулю, поэтому `Velocity.Z` при подключении обнуляется и линейный интегратор `DynamicEntityModule` не складывает падение дважды; X/Y он продолжает двигать как раньше.
- Объект, заспавненный внутри террейна (scripted Z — не высота земли), один раз ставится на поверхность над ним (окно 12 unit — как выталкивание из мира при создании `CPhysical`); покадровый шаг вверх не поднимает.
- Над пустотой (нет COLL — вода, обрыв) падение останавливается на safety floor `z = -100` с флагом `noGround`, вместо того чтобы висеть в воздухе.
- Модуль `IStateSerializable`: скорость, `FallStartZ`, `grounded`/`atRest`/`hasGround` входят в `ComputeStateHash`, поэтому прогон воспроизводим.
- Диагностика: `World-Physics: objects=N airborne=A grounded=G maxFall=… maxPenetration=… noGround=…` и финальная `World-Physics-Final:` с `landings`/`snapped`/`fellTicks`/`maxFallSpeed`.
- Горизонтальных коллизий нет: объект не упирается в стену и не скользит по ней, а на поднимающемся склоне может уйти внутрь земли.

### Сеть путей

- `--query-zone` читает navigation/info/map zones и cull flags, `--query-path GROUP NODE` выводит world position и next link, `--query-path-nearest X Y Z [--path-kind car|ped|water] [--path-radius R]` ищет ближайший узел графа той же метрикой, что `CPathFind::FindNodeClosestToCoors`.
- `--path-merge-distance R` пересобирает граф с другим радиусом схлопывания extern-пар (default 1 — как в оригинале).
- В D3D9 preview `--world --path-overlay` рисует рёбра графа линиями поверх мира, а `--path-route X Y Z X2 Y2 Z2` — найденный маршрут поверх них; это единственный способ увидеть сеть и маршрут глазами, а не по счётчикам.
- III paths читаются преимущественно из IDE, VC — из IPL; attached coords `/16` получают transform объекта, detached остаются мировыми.
- `PathGraph` делает тайл на каждый bound instance (как `m_mapObjects`), узлами считает только intern-слоты (`type 2`, как `m_pathNodes`), связывает их симметрично по `next` внутри тайла, схлопывает extern-пары ближе 1 unit в межтайловые связи.
- Компоненты связности помечаются как `CountFloodFillGroups`, связи хранят дистанции и ped-флаг `bCrossesRoad`; `TryFindRoute`/`--query-path-route` считает кратчайший маршрут по этим дистанциям.
- Car-связи несут `CCarPathLink` (направление, midpoint, полосы с наследованием и fallback), `--verify-paths` аудирует граф (симметрия, длины, компоненты, nearest round-trip, exit 4 при расхождении).
- `--spawn-cars N` сеет машины, которые едут по сети с перепланированием маршрута (`PathFollowerModule`), `--spawn-peds N` — пешеходов по ped-сети тем же модулем; `VehicleGroundProbe` проверяет, что машины не висят над дорогой.
- `CPathFind::FindPath`, полноценный `CCarCtrl` и AI ещё отсутствуют.

### D3D9 proof-of-concept

`SharpGTA.D3D9.exe` сохраняет и прежний triangle smoke без игровых ресурсов:

```powershell
src\SharpGTA.D3D9\bin\Release\net40\SharpGTA.D3D9.exe --hidden --frames 2 --exercise-reset --screenshot artifacts\d3d9-reset.bmp
```

- D3D9 textures и static 3D vertex/index buffers используют managed pool; meshes рисуются через `DrawIndexedPrimitive` с оригинальными shared vertices/indices. Screen-space triangle/UI используют `DrawPrimitiveUP`, directional light и D24S8 работают для 3D.
- World models/TXD проходят через Core streaming slots с refcount/LRU; eviction освобождает GPU buffers/textures и CPU caches.
- Bytes доставляются двумя background channel'ами `AsyncByteCache` с byte-бюджетом, но decode/upload остаются на simulation thread; gameplay streaming, IDE/IPL/COL channels и полный `CStreaming` lifecycle отсутствуют.
- Menu/glyph rendering, frontend state/layout и hitboxes разделены; Headless по-прежнему не создаёт GPU/окно.
- Это не полноценный GTA renderer и не Windows XP VM test.

## Проверки

| Команда | Что проверяет |
|---|---|
| `dotnet build SharpGTA.sln -c Release` | сборка всех проектов, `net40` и `net9.0` |
| `tools/test.ps1` | synthetic tests на `net9.0-windows` и `net40`, повторяемость headless |
| `tools/check-standalone.ps1` | состав поставки: только проектные файлы, только compile-only targeting pack, централизованный брендинг, `refs/` в `.gitignore` |
| `tools/check-xp.ps1` | статические XP-проверки (API/import allowlist) |
| `tools/test-d3d9.ps1` | managed x86/x64 ABI + живой D3D9 create/reset/draw/readback/present с pixel assertions |
| `tools/test-launcher.ps1` | реальный MSHTML DOM/bridge, темы, preview, запуск D3D9, сохранение профиля |
| `tools/test-model.ps1` | реальный `PLAYER.DFF`/TXD через D3D9: hierarchy, light, depth, readback, Reset, двухclump'овый ped |
| `tools/test-world.ps1` | III streamed static world, sector candidates против linear scan, LOD, capacity/byte budget, clock/timed objects, спавн и рециклинг, `--play` |
| `tools/test-real-assets.ps1` | оба дерева в `refs/`, если они есть; иначе честно печатает `SKIP` |

```powershell
powershell -NoProfile -File tools/test.ps1
powershell -NoProfile -File tools/check-standalone.ps1
powershell -NoProfile -File tools/check-xp.ps1
# На Windows с рабочим D3D9: managed x86/x64 ABI + живой GPU smoke.
powershell -NoProfile -File tools/test-d3d9.ps1
powershell -NoProfile -File tools/test-launcher.ps1
powershell -NoProfile -File tools/test-model.ps1
powershell -NoProfile -File tools/test-world.ps1
# Если оригинальные деревья лежат в refs/, дополнительно:
powershell -NoProfile -File tools/test-real-assets.ps1
```

`tools/test-d3d9.ps1`, `tools/test-launcher.ps1`, `tools/test-model.ps1` и `tools/test-world.ps1` — живые Windows/GPU-сценарии, они не входят в обязательный headless CI. Отсутствие оригинальных данных печатает `SKIP/NOT RUN`, а не выдаётся за пройденный real-asset test. Живой Windows XP SP3 / .NET 4.0 ещё не проверялся: современная Windows/.NET 4.8 и статические проверки не заменяют XP VM smoke test.

## CI и артефакты

CI на `windows-latest` собирает `net40` и `net9.0`, запускает все tests и static checks, а затем публикует один артефакт на 30 дней:

- **`SharpGTA-net40-Windows`** — каталог `SharpGTA/` с EXE/DLL/config, `README.md`, `NOTICE.md` и `docs/`; скачивается через **Actions → run → Artifacts**. Вложенных ZIP, `.pdb`, `refs/`, `obj/` и `bin/` внутри нет, исходники — обычный git checkout (**Code → Download ZIP**).

Оригинальные игровые ресурсы в артефакты не входят; на чистом CI real-asset suite корректно помечается `SKIP`. Подробности и локальная упаковка (`tools/package-release.ps1`) — в [docs/CI.md](docs/CI.md).

## Структура репозитория

| Путь | Назначение |
|---|---|
| `src/SharpGTA.Core` | math, bounded I/O, форматы, модели, статический мир, deterministic runtime. Не знает о Win32/D3D и не ссылается на игровые профили |
| `src/SharpGTA.Games.III` | пути, лимиты и схемы GTA III |
| `src/SharpGTA.Games.VC` | отдельные пути, лимиты и схемы Vice City |
| `src/SharpGTA.Headless` | консольный host с null audio/presentation, без зависимости от D3D9 |
| `src/SharpGTA.Presentation` | общий serializer launcher/frontend settings, без native UI и игровых профилей |
| `src/SharpGTA.D3D9` | Win32/D3D9 triangle/3D meshes, textures/glyphs, III frontend, model и static world preview, readback/BMP и Reset |
| `src/SharpGTA.Launcher` | standalone MSHTML launcher с общими frontend settings и прямым запуском D3D9 |
| `tests/SharpGTA.Tests` | собственный dependency-free test runner; синтетические данные не требуют игровых ресурсов |
| `docs/` | архитектура, дорожная карта, real-asset измерения, CI, референсы |
| `refs/` | локальные оригинальные данные и референсы; целиком ignored, в Git не попадает |

## Документы

| Документ | О чём |
|---|---|
| [docs/ROADMAP.md](docs/ROADMAP.md) | этапы, честный статус и следующие шаги |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | границы и устройство текущего кода |
| [docs/REAL-ASSETS.md](docs/REAL-ASSETS.md) | измерения на двух реальных деревьях |
| [docs/CI.md](docs/CI.md) | workflow, артефакты и ограничения CI |
| [docs/REFERENCE-SOURCES.md](docs/REFERENCE-SOURCES.md) | снапшоты re3/reVC/librw и границы использования |
| [docs/RESOURCE-COMPATIBILITY.md](docs/RESOURCE-COMPATIBILITY.md) | Long Term: межигровая загрузка ресурсов |
| [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md) | как статически реверсить бинарники, когда исходников мало |
| [IDEAS.md](IDEAS.md) | multiplayer и будущие направления |
| [NOTICE.md](NOTICE.md) | происхождение и кредиты |
| [docs/README.md](docs/README.md) | индекс документов |

## Брендинг

Видимое название, версия, tagline, URL и assembly metadata задаются **в одном месте** — `Directory.Build.props`:

```xml
<BrandName>SharpGTA</BrandName>
<BrandVersion>0.1.0</BrandVersion>
<BrandTagline>A managed engine for GTA III and Vice City</BrandTagline>
<BrandHomeUrl></BrandHomeUrl>
```

При сборке Core генерирует `Branding.g.cs`, поэтому консоль, Win32-окно D3D9 PoC и свойства файлов используют одни значения. Технические имена проектов/namespace/EXE не участвуют в пользовательском брендинге и не входят в state hash. Для смены публичного названия не нужно искать строки по всему коду. Юридические notices и имена оригинальных игр брендингом не заменяются.

## Git и локальные материалы

- `refs/` целиком исключён в `.gitignore`: туда можно складывать референсы, оригинальные ресурсы и приватные файлы.
- `bin/`, `obj/`, `artifacts/`, логи, saves и IDE-файлы также игнорируются.
- Git-репозиторий уже инициализирован. Локальное имя автора: `SharpGTA Agent`; глобальная конфигурация Git не менялась.

## Лицензии и атрибуции

SharpGTA — новый управляемый код, разрабатываемый по алгоритмам, структурам данных и поведению re3/reVC/librw. Кредиты и ограничения:

- **re3 / GTA III reverse engineering**, снапшот `3233ffe1c4b99e8efb4c41c6794b4fce880cf503`.
- **reVC / GTA Vice City reverse engineering**, снапшот `a16fcd8d6a79e433c1c6e73d540f1bbe27e14164`.
- **librw**, снапшот `18532c2e13efbc1aa43f0b00b4459831f9414de0` — источник RenderWare DFF/TXD layouts и decode-алгоритмов. Native librw не подключается и не поставляется; MIT notice сохранена в `docs/licenses/librw-MIT.txt`.
- **DPTDOOM2** — технологический образец standalone/headless/build/testing; его код и ресурсы в проект не копировались.

Благодарность авторам и участникам re3/reVC за исследование и публикацию своей работы. В их README указано, что они не считают возможным выдать коду лицензию; код предназначен для образовательных, документационных и modding-целей, без поощрения пиратства/commercial use, с открытыми derivative works и proper credit. Этот репозиторий публикует свой исходный текст и сохраняет данный notice. Отдельная лицензия SharpGTA пока владельцем не выбрана; отсутствие файла LICENSE не означает передачу прав на чужие работы.

Grand Theft Auto, GTA III и GTA Vice City принадлежат соответствующим правообладателям. Названия используются только для обозначения совместимости. Оригинальные исполняемые файлы, RenderWare DLL, игровые ресурсы, текстуры, модели, аудио, saves и другие данные правообладателей не включаются. Для запуска требуется собственная лицензионная копия игры. Сторонние runtime-библиотеки не поставляются.

Полный текст — в [NOTICE.md](NOTICE.md), границы референсов — в [docs/REFERENCE-SOURCES.md](docs/REFERENCE-SOURCES.md).