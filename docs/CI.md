# GitHub Actions CI

Workflow: `.github/workflows/ci.yml`.

Запускается на `push` и `pull_request` в `main`, а также вручную через **Run workflow** (`workflow_dispatch`). Работает на `windows-latest`, поскольку `net40` и `.NET Framework` проверяются на Windows.

## Шаги

1. Устанавливается .NET SDK `9.0.318` из `global.json`.
2. Кэшируется только `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3.
3. `dotnet restore SharpGTA.sln`.
4. `dotnet build SharpGTA.sln -c Release --no-restore`.
5. `tools/test.ps1 -NoBuild`: все synthetic tests на `net9.0` и `net40`, повторяемость headless.
6. `tools/test-real-assets.ps1`: проверки оригинальных деревьев, если они есть.
7. `tools/check-standalone.ps1`.
8. `tools/check-xp.ps1`.
9. `tools/package-release.ps1` собирает `artifacts/release/SharpGTA` из net40-выходов трёх хостов (только `.exe`, `.dll`, `.exe.config`), добавляет `README.md`, `NOTICE.md` и `docs/*.md`, вызывает `tools/package-artifact.ps1` (проверка состава и запуск EXE с `--version`/`--check`, без окна/GPU) и создаёт `artifacts/SharpGTA-net40-Windows.zip` с единственным корнем `SharpGTA/`.
10. `actions/upload-artifact` публикует ровно один артефакт — содержимое `artifacts/release/` (один каталог `SharpGTA/`).

Все проверки обязательны; ошибка любого шага ломает job. CI использует только `contents: read` и не требует secrets.

## Скачиваемые артефакты

После успешного workflow: **Actions → выбранный run → Artifacts**.

Публикуется **один** артефакт:

- **`SharpGTA-net40-Windows`** — каталог с единственным корнем `SharpGTA/`:
  - `SharpGTA.Headless.exe`, `SharpGTA.D3D9.exe`, `SharpGTA.Launcher.exe` с `*.exe.config`;
  - managed DLL: `SharpGTA.Core.dll`, `SharpGTA.Games.III.dll`, `SharpGTA.Games.VC.dll`, `SharpGTA.Presentation.dll`;
  - `README.md`, `NOTICE.md`, `docs/ARCHITECTURE.md`, `docs/CI.md`, `docs/REAL-ASSETS.md`, `docs/REFERENCE-SOURCES.md`, `docs/RESOURCE-COMPATIBILITY.md`, `docs/REVERSE-ENGINEERING.md`, `docs/ROADMAP.md`.

Сейчас это 19 файлов. Внутри нет ни вложенных ZIP, ни второго уровня каталогов (`package/package/...`), ни `refs/`, `obj/`, `bin/`, `artifacts/`, `.git`, логов, BMP-скриншотов и `.pdb`. Target — .NET Framework 4.0; на современной Windows можно запускать сразу. Для оригинальных данных передать `--root` локальной игровой папке.

Исходники отдельным артефактом не публикуются: полный и воспроизводимый снимок уже доступен через git checkout / **Code → Download ZIP**, а прежний `SharpGTA-Source` был полным дублем дерева (плюс служебные `AGENTS.md`/`PROMPT.md` и ручные glob-исключения `!**/bin/**`, которые легко разъезжаются с `.gitignore`).

Срок хранения — 30 дней, `if-no-files-found: error`. `refs/`, GTA EXE/IMG/DFF/TXD/COL/GXT/SCM/save и сторонние runtime DLL в артефакты не входят. Build-time reference assemblies в пакет не копируются.

## Локальная упаковка

```powershell
dotnet build SharpGTA.sln -c Release
powershell -NoProfile -File tools/package-release.ps1
# artifacts/release/SharpGTA            — ровно то, что публикует CI
# artifacts/SharpGTA-net40-Windows.zip  — тот же пакет одним архивом с корнем SharpGTA/
```

`tools/package-release.ps1` падает, если в net40-выходе появился неожиданный файл (например `*.runtimeconfig.json`), если `package-artifact.ps1` нашёл запрещённый состав, если в архиве больше одного корня, есть дублирующиеся имена, обратные слэши или запрещённое расширение. В конце печатается дерево архива, число файлов и размер в байтах. Отдельная проверка одного каталога без упаковки: `powershell -NoProfile -File tools/package-artifact.ps1 -Directory artifacts/release/SharpGTA`.

## Символы отладки (`.pdb`)

`.pdb` намеренно **не входят** в релизный архив и не публикуются отдельным артефактом:

- у проекта нет внешнего crash-reporting пайплайна, который сопоставлял бы стектрейсы пользователей с символами, поэтому в поставке они не используются;
- это 218 544 байта из 887 720 (примерно четверть «до») без функциональной пользы для конечного пользователя;
- локально символы никуда не исчезают: `dotnet build SharpGTA.sln -c Release` оставляет их в `src/*/bin/Release/net40`, и отладка собственной сборки работает как раньше;
- если появится crash reporting, символы стоит отдавать отдельным `SharpGTA-net40-Windows-symbols` артефактом, а не раздувать релизный пакет.

`tools/package-artifact.ps1` теперь отклоняет `.pdb`, поэтому регресс не пройдёт молча.

## Ассеты и ограничения

GitHub не скачивает GTA, IMG, EXE или другие игровые ресурсы. На чистом runner каталог `refs/` отсутствует, поэтому real-asset script печатает `SKIP` и завершается успешно. Это не считается real-asset pass. Полные локальные результаты обеих игр документируются отдельно в `docs/REAL-ASSETS.md`.

`net40` собирается и запускается с помощью .NET Framework на Windows runner. `net9.0` / `net9.0-windows` используются для второго runtime. Общие tests включают streaming slots/refcount/LRU, async byte cache (off-thread delivery, byte LRU, eviction protection, Dispose), entity pool handle/generation, entity classification по `OBJECT.DAT`/path-моделям, world-entity base с динамическими objects/peds/vehicles и секторной регистрацией, clock-driven timed-object lifecycle, sector grid/main-overlap/scan-code queries, path graph (per-instance tiles, intern-only nodes like `m_pathNodes`, symmetric two-sided `next` links, 1-unit external-pair crossings, flood-fill components, link distances, ped crossing flags and `CCarPathLink` lane data, Dijkstra routes, weighted nearest-node metric, lazy rebuild) и line-list path overlay в D3D9 (сегменты + проверка цветов на пикселях), D3D9 vtable/HRESULT/layout/import/BMP/matrix, DFF frame hierarchy и free-fly/LOD/static scene checks, которые не создают окно или GPU. Живые `tools/test-d3d9.ps1`, `tools/test-model.ps1` и `tools/test-world.ps1` намеренно не входят в обязательный CI job: им нужен доступный D3D9 device, а model/world smoke — ещё и локальные оригинальные ресурсы. Локально они проверяют managed x86/x64 ABI и реальный create/reset/draw/readback/present с pixel assertions на `net40` AnyCPU/x86 и `net9.0`; world smoke также проверяет menu transition, input, COLL query, byte-budget eviction, timed-object clock transitions, sector-index verification и рендер заспавненных dynamic entities.

**GitHub CI не является проверкой Windows XP**: XP static checks дополняются обязательным будущим XP VM smoke test. D3D9 smoke на современной Windows также не доказывает поведение на XP GPU/driver. MSHTML Launcher тестируется отдельным локальным `tools/test-launcher.ps1`: real DOM/bridge, theme, preview, D3D9 launch и settings round-trip. Он не входит в обязательный CI job, чтобы не требовать интерактивную desktop-сессию; synthetic launcher tests остаются в общем suite. Те же команды доступны локально; см. `AGENTS.md` и `README.md`.
