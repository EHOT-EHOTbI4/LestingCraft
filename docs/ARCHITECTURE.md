# LestingCraft — архитектура

## Обзор

LestingCraft — воксельная песочница на Unity 6 (`6000.7.1f1`) и URP 17.7.
Мир представляет собой потоковую сетку чанков `16 × 256 × 16`. Генерация и
meshing выполнены на Unity Job System / Burst; материалы и текстуры создаются
во время работы.

Основные константы находятся в `Assets/Scripts/Core/Constants.cs`:

| Константа | Значение |
|---|---:|
| `ChunkWidth` | 16 |
| `ChunkHeight` | 256 |
| `ChunkDepth` | 16 |
| `SeaLevel` | 66 |
| `ViewDistance` | 6 |

## Генерация мира

`Assets/Scripts/World/TerrainGenerator.cs` содержит:

- `TerrainField` — чистое вычисление колонки по мировым координатам;
- `GenerateChunkJob` — заполнение твердого тела, воды и `BiomeIds` в halo;
- `PlaceTreesJob` — детерминированное placement деревьев и наземных деталей.

Высота формируется из continent/regional noise, ridged mountain noise,
эрозионных каналов, озёрных масок и detail-полей. Domain warping применяется
к координатам рельефа, а локальный detail вычисляется до выбора биома, чтобы
не создавать скачок на его границе. Береговая ширина `beachWidth` используется
согласованно для биома и песчаной полосы.

Водная поверхность имеет плоскость `SeaLevel`; последний водный воксель находится
на `SeaLevel - 1`. Это важно для отсутствия вертикальных водных стенок и для
согласованности с mesher.

## Чанки и потоковая загрузка

`Chunk` хранит `NativeArray<byte> Voxels` и `BiomeIds` в halo-сетке. Реальный
объём чанка находится внутри одноблочного halo.

`ChunkManager`:

- enqueue visible chunks вокруг игрока;
- выполняет generation и dependent tree pass;
- синхронизирует кардинальные граничные halo-слои после генерации пачки;
- помечает на пересборку только меши, halo которых изменился;
- применяет edits игрока к реальному объёму и halo загруженных чанков;
- unloads chunks за пределами hysteresis band.

Halo не является независимым вторым генератором: граничные значения берутся из
реального объёма соседа. Это уменьшает риск устаревших водных и terrain граней
при загрузке чанков.

## Meshing

`Assets/Scripts/Meshing/GreedyMesher.cs` строит три `MeshBuffers`:

- `opaque` — твердые блоки;
- `leaf` — листва и crossed ground details;
- `liquid` — вода и лава.

Face culling учитывает соседние воксели через halo. Halo воксели не должны
владеть собственной геометрией чанка, иначе соседи создают дублирующие грани.
UV прикреплены к мировым углам greedy quad и не проходят через `frac()`.

## Блоки и биомы

`Assets/Scripts/Voxel/Block.cs` содержит `BlockType` и `BlockDatabase` с 44
определениями. Метаданные включают solid/opaque/liquid/leaf/groundDetail флаги,
roughness, AO, emissive и tint.

`Assets/Scripts/Biomes/BiomeDef.cs` содержит 22 `BiomeData`. Климатические
координаты выбирают крупные территории; высота отдельно определяет океан,
берег и высокогорье.

## Текстуры и материалы

`BlockTextureFactory` создаёт procedural `Texture2DArray` для albedo и normal.
Mip chain создаётся во время generation; текущие настройки — `FilterMode.Bilinear`
и `anisoLevel = 4`. Верхняя grass slice не содержит тёмной почвенной кромки;
боковые грани terrain читают отдельный dirt slice. `MaterialFactory` создаёт
материалы для terrain, leaves и water/lava. Shader assets сохраняются в проекте,
чтобы IL2CPP не удалил их при runtime `Shader.Find`.

## Освещение

`RuntimeBootstrap` создаёт directional sun, global volume, camera и sky.
Текущие настройки теней: soft shadows, `shadowStrength = 0.60`,
`shadowBias = 0.08`, `shadowNormalBias = 0.65`.

`VoxelTerrain.shader` и `VoxelLeaves.shader` добавляют hemisphere ambient и
shadow fill вместо простого увеличения яркости. `VoxelWater.shader` отвечает
за водную/lava поверхность. Небо и облака не являются частью terrain generator
и не были переписаны на этом этапе.

## Bootstrap и CI

`PipelineBootstrap` настраивает pipeline, сцену и materials при инициализации
редактора. `RuntimeBootstrap` создаёт игровые объекты во время work.

`.github/workflows/build.yml` выполняет:

1. `tools/validate_source.py`;
2. сборку Windows player;
3. запуск `--lc-screenshot`;
4. upload screenshots, build и текстовых audits.

Подробный список реализованных функций, результатов и известных ограничений
находится в [WORLD_GENERATION.md](WORLD_GENERATION.md).
