# Дорожная карта и честный статус

Легенда: `[x]` работает и покрыто synthetic tests; `[~]` есть узкая основа, но не полная совместимость; `[ ]` не реализовано. Наличие исходного референса не отмечает пункт как выполненный.

## Этап 0 — воспроизводимый managed/headless фундамент

- [x] SDK solution, C# 4, `net40` shipping + `net9.0` test target, без сторонних runtime dependencies; только compile-only targeting pack.
- [x] Единый брендинг через `Directory.Build.props` и generated `Branding.g.cs`.
- [x] Git init, root `refs/` в `.gitignore`, локальный Git author `SharpGTA Agent`.
- [x] Root-scoped read-only FS, invariant tokenizer, little-endian bounds-checked readers.
- [x] Managed Vector2/Vector3/Quaternion/Matrix/bounds и PC CodeWarrior RNG.
- [x] Независимые III/VC definitions, limits, data schemas.
- [x] Deterministic 30 Hz runtime, null input/audio/presentation, game clock, `State@N`.
- [x] Собственный test runner без библиотек, synthetic tests на двух runtimes.

## Этап 1 — asset/content vertical slice

- [x] IMG/DIR directory, multi-image catalog, streaming reads без загрузки всего IMG.
- [x] III/VC GXT main TKEY/TDAT и VC TABL mission tables, raw code units.
- [~] DAT/IDE/IPL: порядок и основные objs/tobj/cars/peds/weap/inst; zones/cull/occl/paths typed, 2dfx/pick пока raw.
- [x] Legacy COLL reader, sphere/box/triangle local queries, vertical static ground query.
- [x] Model registry + static IPL world + sector broad phase + bounded diagnostics.
- [x] RenderWare chunk inventory и static non-native DFF: Clump/FrameList/GeometryList/Atomic, geometry/morph, materials/texture refs, BinMesh list/strip, multi-clump и stale parent lengths.
- [x] DFF HAnim, old/split Skin и MatFX (включая embedded textures) читаются на всех реальных DFF; counters в `--dff[-entry]/scan`.
- [~] Animation/skinning/render behavior: IFP читается, сэмплируется на реальном скелете, крутится по 30 Hz и играет на актёрах (`ActorAnimationModule`, `--animate-actors`, скорость из mover'а), оба формата skin деформируются точно (`bindDelta=0`, старые VC/III-скины включены), но анимации в preview, blending и GPU-скиннинг ещё не сделаны.
- [x] Smoke `LoadStandard()` на двух локальных реальных III/VC trees, обоих runtimes; counts в `docs/REAL-ASSETS.md`.
- [x] Начальная синхронная загрузка 30 VC COLL-ресурсов из IMG до первого IPL и реальные ground queries.
- [ ] Расширенные golden manifests/запросы для retail variants; bounds-based streaming/eviction ещё впереди.
- [x] Typed zones/cull/occlusion и IDE/IPL path groups с III/VC layouts, world transforms и `--query-zone`/`--query-path`; полный CPathFind/AI не реализован.
- [x] Static model draw distance и suffix-after-three LOD pair (`LODerind02` ↔ `dinerind02`) с handoff по non-LOD near distance; timed (`tobj`) visibility по `GameClock` работает, dynamic/entity LOD не реализован.
- [ ] Typed 2dfx/pick, handling/object/surface/pedstats/weapon/timecycle/water configs и полный path graph preparation.
- [x] Полное чтение всех nonempty DFF из локальных IMG: III 3134 + 4 empty placeholders; VC 4617; ноль malformed entries.
- [x] PC D3D8 TXD dictionaries, palettes, mip levels и RGBA decode реальных uncompressed/DXT1/DXT3 форматов; полный IMG scan обеих игр проходит. DXT5 покрыт synthetic tests.
- [ ] Оставшиеся DFF plugins/native branches и специальные PAL4/DXT2/DXT4/PS2 asset decoders, если появятся соответствующие samples/потребность.
- [x] IFP animation packages: `ANLF`/`ANPK`, `INFO`/`NAME`/`DGAN`/`CPAN`/`ANIM`, `KR00`/`KRT0`/`KRTS`; инверсия кватернионов, перевод абсолютных времён в дельты и снятие flips как в `CAnimManager::LoadAnimFile`. Агрегаты и именованные анимации обеих игр в `docs/REAL-ASSETS.md`.
- [x] IFP из IMG: `GameDataLoader.LoadIfpEntry` (bounds по секторам DIR, ошибка с именем записи), `--ifp-entry NAME` (repeatable, работает с `--ifp-animation`/`--ifp-model`/`--ifp-time`/`--animate-actors`) и `--ifp-scan` по всем IFP-записям всех `--img` с `IFP-Scan:`/`IFP-Scan-Error:`. Cutscene-корпус `ANIM/cuts.img` покрыт целиком: III 80 пакетов (228 анимаций, 1 845 331 кадр), VC 76 (371, 5 321 665), плюс 28 IFP в VC `MODELS/GTA3.IMG`, `failed=0`; cutscene-клип (`cs_loot`, `CSplay`) сэмплируется на реальных cutscene-скелетах. Camera-треки в отдельных `.anm` — не IFP и пока не читаются.
- [x] Сэмплирование IFP: `AnimationSampler` повторяет `CAnimBlendNode::FindKeyFrame`/`Update` (шаг по дельтам, slerp кватернионов и lerp translation, clamp в конце, wrap по длине последовательности), `AnimationBinding` привязывает последовательности к кадрам DFF по имени узла (skinned — по ped bone tag из `GameDefinition.PedBones`/`IPedBoneTable`, как `RpAnimBlendClumpFindFrame`; без таблицы — только по имени кадра), поза пишется как в `FrameUpdateCallBack`: поворот заменяет, translation складывается с rest-позицией. Headless — `--ifp-model`/`--ifp-time` с `IFP-Pose`.
- [x] CPU-скиннинг: `SkinDeformer`/`SkinBinding` строят `inverseBind * boneWorld`, привязывают кости к кадрам по HAnim node id кадра (`HIERNODEID`), а имя из `IPedBoneTable` берут как фолбэк для кадров без HAnim; без таблицы — по bind-матрицам. Оба layout'а Skin хранят инверсию bind-матрицы (в legacy Atomic Skin — саму bind-матрицу), bind-матрицы живут в пространстве кадра атомика, а не HAnim-родителя. `--skin` печатает `IFP-Skin:` с `bindDelta` (bind-поза обязана вернуться в исходные вершины) и `unsupported=` только для скинов, чьи кости честно не разрешаются.
- [x] Playback-часы: `AnimationPlayer` владеет временем клипа (double-аккумулятор, `Advance`/`Seek`, speed, looping, `Finished`), сэмплирует позу и отдаёт world-матрицы; `--ifp-play` прогоняет клип на 30 Hz и печатает `wraps`, `maxStep` (плавность) и `loopGap` (непрерывность петли).
- [x] Извлечение velocity из mover'а: `AnimationPlayer.CycleDisplacement`/`CycleSpeed` (смещение корня за цикл / длительность) и `Velocity` (дельта между тиками с компенсацией перехода петли, как `velocity2d += end` в `FrameUpdateCallBackWithVelocityExtraction`); `IFP-Play:` печатает `mover`/`speed`/`tickSpeed`. Реальные клипы дают III `walk_civi` 1.306 u/s и `run_civi` 5.86 u/s, VC `WALK_civi` — in-place (`mover=0`).
- [x] Актёры играют клип: `ActorAnimationModule` (`--animate-actors`) привязывает клип к DFF-скелету педа, ставит скорость актёра из mover'а (`--spawn-ped-speed` заменяется на `walk_civi` 1.306 u/s), масштабирует часы клипа под эту скорость, крутит позу каждый тик и входит в state hash через `WriteState`/`PoseDigest` (`Path-Animation:`). `ActorsSource`/`Sync` переносят клип на заменяемых актёров при `--recycle` (`adopted=`/`released=`).
- [x] Смешивание клипов: `AnimationBlend` держит 1..N `AnimationPlayer` с весами, складывает кватернионы с учётом полушария (`FIX_BUGS` в re3) и нормализует, translation — только по каналам с translation; обычный канал вносит `w * (1 - Σ partial)`, partial — свой вес; каналы сопоставляются по кадру clump'а (`SequenceFrames`), а не по индексу. `--ifp-blend CLIP_B --ifp-blend-weight W` печатает `IFP-Blend:`; вес 0/1 бит-в-бит равен одиночному клипу, 0°+90° при 0.5 даёт 45°.
- [ ] Анимации на актёрах в preview, crossfade по времени (`blendDelta`), подключение бленда к `ActorAnimationModule`, blending/partial weights на актёрах и SCM VM с отдельными numeric opcode tables III/VC.

## Этап 2 — streaming и simulation world

- [~] Model/TXD streaming slots: states/refcount/priority/Deferred, sync `LoadAllRequested`, visible-scene requests, LRU eviction и CPU/GPU unload hooks; полный `CStreaming` lifecycle и channel states ещё нет.
- [~] Два async I/O channel (`AsyncByteCache`, 2 background threads) доставляют только bytes для DFF/TXD с bounded byte LRU (`--byte-budget`); decode/binding/mutation остаются на simulation thread, prefetch ring работает. IDE/IPL/COL/IMG loading и gameplay streaming пока синхронны.
- [ ] III level collision loading и VC slot-based streamed collision как отдельные modules.
- [~] Entity pools/handles, sector lists, buildings/objects/dummies, LOD/time visibility. Готовы fixed `EntityPool` с оригинальным handle/generation encoding, `GameClock`-driven `TimeObjectController`, `--time`, оригинальная сетка `CWorld` (100×100×40, main/overlap, scan codes, `QuerySectors` + linear-verify), `OBJECT.DAT` и классификация placements в building/dummy/treadable пулы с handle'ами (`--query-building`), `WorldEntity`-база и динамические objects/peds/vehicles с пулами, секторной регистрацией, линейным движением, детерминированным `DynamicEntityModule` (`--spawn-objects`, state hash) и рендером в D3D9 preview (`--spawn`). Физики/коллизий, AI и анимации динамических entities ещё нет.
- [ ] Полный CPhysical, collision response, moving entities, vertical line/LOS, dynamic objects.
- [~] Path graph preparation, population/car generators, zones/interiors. Готов `PathGraph`: тайл на пару (path-блок, placement), узлы только `type` 2 (intern), симметричные связи по двустороннему предикату `next`, схлопывание extern-пар в пределах 1 unit в межтайловые связи, flood-fill компоненты (`GroupId`, как `CountFloodFillGroups`), дистанции и ped-флаги `bCrossesRoad` на связях, `CCarPathLink` (direction/midpoint/lane counts с наследованием и fallback), dead-end флаги car-узлов, `TryFindRoute` (Dijkstra по дистанциям), счётчики extern/пустых/битых/непарных слотов, `TryFindNearestNode` с оригинальной метрикой `|dx|+|dy|+3|dz|` и строгим лимитом, диагностика `Path-Graph:`/`Path-Groups:`/`Path-Nearest:`/`Path-Route:`/`Path-Verify:`, запросы `--query-path-*`, `--verify-paths` (аудит графа) и line-list overlay сети и маршрута в D3D9 preview. `PathFollowerModule` уже ведёт и машины (car-узлы), и пешеходов (ped-узлы) вдоль маршрута (`--spawn-cars`/`--spawn-peds`, общий модуль и один интегратор), а `Path-Follow` печатает выбранные модели, чтобы actor на `null`-модели не считался живым; машина едет в полосе (`CarLanes`, `LANE_WIDTH`/`OneWayLaneOffset`, `Path-Lanes`), так что встречные не сливаются в одну линию, останавливается на светофорах (`TrafficLights`, `Path-Lights`, `holds=`) и держит зазор до лидера (`VehicleGap`), поэтому за красным светом встаёт очередь, а не одна общая точка; пешеходы ждут фазу на помеченных переходах (`pedLinks`). `TrafficPopulationModule` (`--recycle`) замыкает рециклинг: закончивший маршрут actor деспавнится из мира и заменяется на другом узле, население держится на target, `Path-Traffic` показывает live/target и spawned/despawned/recycled. `CPathFind::FindPath` как bucket queue, удаление изолированных ped-узлов, полноценный `CCarCtrl`, плотность по зонам, спавн вокруг игрока, случайный выбор полосы, перестроения в узлах, анимация и настоящие коллизии `CPhysical` (сейчас только дистанция в полосе) ещё нет.
- [ ] Canonical world snapshot, stable iteration/IDs, replay и divergence dumps.
- [ ] Wall-clock compatibility timer в дополнение к deterministic driver; replay/pause profiles.

## Этап 3 — gameplay III/VC

- [~] Player/ped AI, animation state, weapons, vehicles и VC bikes/boats/flying. Первый кусок игрокоподобного движения есть: `CharacterMoveModule` берёт `InputFrame`, идёт со скоростью, не проходит сквозь COLL-стены (`StaticWorld.QueryRay`, три зонда на высоте груди, скольжение по нормали) и имеет вертикаль `CPhysical::ApplyGravity` (падение с края и приземление по `QueryVertical`, `IsGrounded`); в headless это `--walk X Y Z DX DY SPEED`, в D3D9 preview — `--play` с камерой третьего лица, WASD относительно камеры и укорачиванием выноса по `QueryRay`. Тело — два кольца зондов (0.45 и грудь), поэтому низкие препятствия перешагиваются, а всё выше блокирует; другие актёры — цилиндры с односторонней реакцией (упирается, но не толкает). Нет ответа на настоящие наклоны (круче ~45° читаются как стена), транспорта как тела, swept-объёма и анимации; IFP-пакеты уже читаются и сэмплируются на скелете (`--ifp`, `--ifp-model`, `--ifp-time`), но playback на актёрах, blending и скиннинг ещё не подключены.
- [ ] Camera, game logic, missions/scripts, pickups/garages/restart/weather/water.
- [ ] III MLO/subway/cull-zone specifics; VC interiors/ropes/attractors/set pieces/stinger и др.
- [ ] Отдельные save schemas III/VC и retail compatibility tests; не копировать C++ pointers/struct images.
- [ ] Полный gameplay parity scenarios на оригинальных данных, не только smoke tests.

## Этап 4 — Windows XP presentation

- [~] Win32 window/input host: Unicode окно, message loop и mouse/keyboard input работают в III frontend; общий presentation host ещё не завершён. Headless не использует window device.
- [x] Managed mesh/material/texture DTO, DFF converter, lazy texture cache и NullRenderer с `--render-preview`; реальные PLAYER модели проходят без native APIs.
- [~] D3D9 COM interop без D3DX/D3DCompiler: vtable/HRESULT/layout/import tests, fixed-function triangle/3D meshes, managed vertex/index buffers и `DrawIndexedPrimitive`, managed A8R8G8B8 textures, alpha-blended quads/glyphs, directional light и D24S8; shaders/state cache ещё нет.
- [~] Explicit Reset, COM/surface ownership, managed x86/x64 ABI tests и живой D3D9 triangle/readback/present smoke проходят; автоматическое device-loss recovery и полный игровой renderer ещё впереди.
- [~] GTA frontend: MSHTML Launcher + III start/options/exit, мышь/клавиатура, настройки, разрешение и 5 языков работают на оригинальных TXD/GXT; VC frontend, saves и gameplay bootstrap ещё не подключены. III static DFF model preview и streamed static IPL world preview с free-fly/COLL query, sector-list candidates, draw-distance/LOD handoff, timed-object `GameClock` visibility, bounded LRU pools и async DFF/TXD byte delivery работают, но dynamic peds/vehicles/HUD passes, полный уровень streaming и полный renderer не реализованы.
- [~] Animated actors в D3D9 preview: `--animate-ped CLIP` играет `ANIM/ped.ifp` на первом заспавненном педе или `--play`-игроке. Жёсткая иерархия (все III педы) получает позу из `frameWorld[atomic.FrameIndex]` без записи в GPU (`World-Skin: mode=rigid uploads=0`, `poseDelta` доказывает сдвиг), split-skin пед (VC `FIREMAN.DFF`, `--game vc`) деформируется `SkinDeformer` и переписывает приватный managed vertex buffer каждый кадр (`mode=skinned`, `uploadedVertices=855/кадр`, `bindDelta=0`); клип root-locked, `--recycle` с анимацией запрещён, старые скины честно уходят в `World-Skin-Unsupported`. Заспавненные педы и машины стоят на дороге, а не в ней: `-min.Z` bounds'а модели (`cop` 0.995, `landstal` 1.154) применяется как `lift` только к динамическим `Ped`/`Vehicle` через `BuildVisibleEntities` `placementResolver`, статические IPL-инстансы не двигаются. Blending нескольких клипов, GPU-скиннинг шейдерами и HUD по-прежнему отсутствуют.
- [ ] Audio decoding/mixing и XP-compatible backend, NullAudio для simulation tests.
- [ ] Installer/packaging без сторонних DLL, оригинальные assets остаются у пользователя.

## Этап 5 — hardening и расширения

- [ ] Windows XP SP3 x86 + .NET Framework 4.0 live VM; текущие проверки выполняются на современной Windows/.NET 4.8 и не заменяют XP.
- [ ] Real-asset long soak, malformed/truncated fuzz, low-memory и slow-I/O tests.
- [ ] Multiplayer по [IDEAS.md](../IDEAS.md): snapshots/server authority/dedicated, затем late join/prediction/master/relay.
- [ ] Межигровая загрузка ресурсов по [RESOURCE-COMPATIBILITY.md](RESOURCE-COMPATIBILITY.md): semantic manifests, shared packs, staging/rollback, offline map conversion и запрет слепого смешивания raw IDs/SCM/saves.
- [ ] GTA SA только после стабильных III/VC и пересмотра готовности референсов; сейчас не начат.

## Следующий конкретный шаг

MSHTML Launcher, III frontend, DFF model preview и streamed static IPL world preview уже работают с оригинальными ресурсами, draw-distance/LOD handoff, timed-object clock visibility, async DFF/TXD byte delivery, free-fly/COLL query и D3D9 Reset. Следующий streaming-шаг — sector lists и gameplay entity pools (peds/vehicles/objects), затем gameplay bootstrap. Параллельно остаются VC frontend profile и полный path graph preparation.
