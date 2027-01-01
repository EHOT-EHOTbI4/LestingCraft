# LestingCraft: New Era

Воксельная песочница на **Unity 6.0 (6000.7.1f1)** и **URP 17.7**.
Проект сохраняет блочную стилистику, процедурную генерацию мира и создание
текстур во время работы без бинарных texture assets.

## Возможности

- Чанки `16 × 256 × 16` с одноблочным halo для соседних колонок.
- Greedy meshing на Unity Job System / Burst (`NativeArray`) с тремя категориями:
  `opaque`, `leaf` и `liquid`.
- Процедурные `Texture2DArray` для albedo и normal; метаданные блоков содержат
  roughness, AO, tint и флаги материалов.
- Детерминированный рельеф от `seed`: континентальные океаны, региональные
  побережья, горные хребты, долины, озёра и эрозионные каналы.
- 22 биома с климатическими территориями, отдельными `Plains` и `Mountain`.
- Дубы с несколькими вариантами крон, другие типы деревьев, трава, папоротники,
  тростник, цветы, кусты и камни.
- URP-освещение, мягкие тени, непрерывные UV greedy-граней, mip mapping и
  постобработка.
- Первый лицевой контроллер с Walk и Free-Fly, разрушение и установка блоков,
  hotbar.
- Glassmorphism UI: главное меню, меню паузы, HUD и F3 debug overlay.
- CI/CD: Windows player и реальные in-game screenshot diagnostics через
  GitHub Actions.

## Структура проекта

```
Assets/
  Scripts/
    Core/        Constants chunk/world
    Voxel/       BlockType + BlockDatabase (44 определения блоков)
    Noise/       MathUtil: детерминированный value noise, fBm, ridged noise
    Biomes/      BiomeDef: 22 биома и типы деревьев
    World/       TerrainGenerator, Chunk, ChunkManager
    Meshing/     GreedyMesher
    Rendering/   BlockTextureFactory + MaterialFactory
    Player/      PlayerController + BlockInteraction
    UI/          GameManager + UIManager
  Shaders/       VoxelTerrain / VoxelLeaves / VoxelWater
  Editor/        PipelineBootstrap
Packages/manifest.json
.github/workflows/build.yml
```

Подробности генерации, граничных чанков и проверок находятся в
[docs/WORLD_GENERATION.md](docs/WORLD_GENERATION.md).

## Локальный запуск

1. Установите Unity `6000.7.1f1` или подходящий патч 6000.7 через Unity Hub.
2. Откройте проект. `PipelineBootstrap` при первом запуске настроит URP,
   создаст основную сцену и материалы, необходимые для runtime shaders.
3. Нажмите **Play**. В главном меню выберите **PLAY**.
4. При необходимости повторно запустите **LestingCraft → Bootstrap Project
   (Pipeline + Scene)**.

## Управление

| Клавиша / действие | Действие |
|---|---|
| `W A S D` | Движение / полёт |
| `Space` | Прыжок в Walk / подъём в Free-Fly |
| `Shift` | Спринт / снижение в Free-Fly |
| Мышь | Обзор |
| Колесо мыши | Скорость Free-Fly |
| `F` | Переключение Walk / Free-Fly |
| `Esc` | Пауза / продолжение |
| `F3` | Debug overlay |
| `1–9` | Выбор слота hotbar |
| LMB / RMB | Разрушить / установить блок |

## CI/CD

`.github/workflows/build.yml` сначала запускает `tools/validate_source.py`, затем
собирает **StandaloneWindows64** через `game-ci/unity-builder@v4`. Workflow
запускается при push в `main` и вручную через `workflow_dispatch`.

После сборки CI запускает готовый exe с `--lc-screenshot`. Screenshot runner
создаёт реальные кадры работающей игры через `Texture2D.ReadPixels`, а не
сгенерированные изображения. Артефакт `LestingCraft-Screenshot` включает:

- `screenshot.png` — вид от первого лица;
- `screenshot_overview.png` — общий вид рельефа;
- `screenshot_water.png` — крупный план воды;
- diagnostic кадры и текстовые mesh/render/performance audits.

Зелёная сборка подтверждает компиляцию и выполнение diagnostic runner. Она не
является заменой визуального осмотра или нормального игрового измерения FPS/GPU.

### Необходимые GitHub secrets

| Secret | Назначение |
|---|---|
| `UNITY_EMAIL` | аккаунт Unity |
| `UNITY_PASSWORD` | пароль аккаунта Unity |
| `UNITY_LICENSE` | содержимое лицензии Unity |

Лицензионный файл `Unity_lic.ulf` не должен попадать в репозиторий.

## Заметки

- Локальная компиляция Unity не обязательна для изменений в исходниках: Windows
  build выполняется в GitHub Actions.
- TMP font assets создаются во время работы, если Essentials отсутствуют.
- Terrain field и placement кандидатов используют мировые координаты; диагностика
  CI не доказывает побитово идентичный результат для всех порядков загрузки.
