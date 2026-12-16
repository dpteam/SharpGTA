# Документы SharpGTA

Индекс документации. Все ссылки относительны этой папки, если не указано иное.

| Документ | О чём |
|---|---|
| [ROADMAP.md](ROADMAP.md) | Этапы 0–5, честный статус по каждому пункту, измеренные числа и следующие шаги. |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Как устроен текущий код: границы модулей, content pipeline, streaming, мир, path graph, D3D9 PoC, frontend. |
| [REAL-ASSETS.md](REAL-ASSETS.md) | Измерения на двух локальных деревьях GTA III / Vice City: counts, дельты, пробы и границы проверки. |
| [CI.md](CI.md) | Workflow GitHub Actions, состав артефактов и что CI намеренно не проверяет. |
| [REFERENCE-SOURCES.md](REFERENCE-SOURCES.md) | Снапшоты re3/reVC/librw, основные файлы для переноса и ограничения использования. |
| [REVERSE-ENGINEERING.md](REVERSE-ENGINEERING.md) | Порядок статического реверса `gta3.exe` / `gta-vc.exe`, когда исходников и референсов не хватает. |
| [RESOURCE-COMPATIBILITY.md](RESOURCE-COMPATIBILITY.md) | Long Term: межигровая загрузка ресурсов, manifests, staging/rollback, запрет смешивания raw ID. |
| [licenses/librw-MIT.txt](licenses/librw-MIT.txt) | Оригинальная MIT notice librw (snapshot из `REFERENCE-SOURCES.md`). |

Документы в корне репозитория:

| Документ | О чём |
|---|---|
| [../README.md](../README.md) | Что это, требования, быстрый старт, проверки, структура. |
| [../PROMPT.md](../PROMPT.md) | Основное ТЗ проекта. |
| [../AGENTS.md](../AGENTS.md) | Правила работы агентов, инварианты и обязательные проверки. |
| [../IDEAS.md](../IDEAS.md) | Multiplayer и другие будущие направления. |
| [../NOTICE.md](../NOTICE.md) | Происхождение, кредиты и ограничения лицензий. |

Правило разделения: **ROADMAP** отвечает «что сделано и что дальше», **ARCHITECTURE** — «как это устроено», **REAL-ASSETS** — «чем это подтверждено на данных». Дублировать детали реализации в ROADMAP не нужно — там ссылки.