# LestingCraft — CI/CD

## Запуск workflow

`.github/workflows/build.yml` выполняется при push в `main` и вручную через
`workflow_dispatch`. Для одной ветки используется concurrency group, поэтому
новый запуск может отменить предыдущий.

Workflow выполняет следующие шаги:

1. `tools/validate_source.py` проверяет инварианты исходников.
2. Кэширует `Library` для ускорения последующих сборок.
3. Настраивает Docker data root, если это требуется Unity container image.
4. Собирает **StandaloneWindows64** через `game-ci/unity-builder@v4` с методом
   `LestingCraft.Editor.CIBuild.BuildWindows`, `targetPlatform =
   StandaloneWindows64`, `versioning = None` и `containerRegistryImageVersion = 4`.
5. Запускает собранный exe с аргументом `--lc-screenshot`.
6. Загружает Windows build и screenshot/diagnostic артефакты.

Для Unity нужны secrets `UNITY_EMAIL`, `UNITY_PASSWORD` и `UNITY_LICENSE`.
Файл `Unity_lic.ulf` нельзя коммитить.

## Screenshot step

Workflow запускает `build\StandaloneWindows64\StandaloneWindows64.exe` в рабочем
каталоге сборки и перенаправляет stdout/stderr в файлы. Ожидание процесса
ограничено `WaitForExit(180000)`; при timeout процесс принудительно останавливается.

Затем workflow выводит в лог diagnostic files и проверяет:

- `chunkmanager_error.txt`, `texture_error.txt`, `shader_error.txt` и
  `diagnostic_error.txt` не должны быть непустыми;
- `screenshot_status.txt` должен существовать и начинаться с `OK `;
- процесс не должен быть остановлен по timeout и должен вернуть код `0`;
- `screenshot.png` должен быть создан.

## Screenshot runner

`ScreenshotRunner.ScreenshotRoutine()` в `RuntimeBootstrap.cs`:

1. Ждёт один кадр, находит `GameManager`, `ChunkManager` и player.
2. Запускает игру с `gm.DefaultSeed`, очищает фоновый world и временно использует
   `ViewDistance = 7` для CI overview.
3. Выбирает детерминированную точку через `FindSpawnPosition`.
4. Ожидает meshing центральной области с радиусом `3` до `100` секунд и даёт
   оставшимся nearby chunks время завершиться.
5. Останавливает streaming и `Time.timeScale`, фиксирует камеру и скрывает UI.
6. Снимает gameplay, overview и water кадры, а также diagnostic isolated frames
   для albedo terrain, освещения, листвы, текстур и дуба.
7. Записывает `screenshot_status.txt`, mesh/render/performance audits и завершает
   приложение с кодом результата.

Кадры создаются из framebuffer работающей игры через `Texture2D.ReadPixels`;
это не AI-generated изображения.

## Diagnostic files

| Файл | Содержимое |
|---|---|
| `screenshot_status.txt` | результат и параметры capture |
| `diagnostic_terrain_albedo.png` | albedo terrain до lighting и biome tint; листва показана constant color для изоляции |
| `screenshot_stdout.txt`, `screenshot_stderr.txt` | stdout/stderr процесса |
| `chunkmanager_error.txt` | ошибка инициализации `ChunkManager` |
| `texture_error.txt` | ошибка создания текстур |
| `shader_error.txt` | ошибка shader |
| `diagnostic_error.txt` | ошибка diagnostic capture |
| `mesh_validation.txt` | инварианты source mesh |
| `mesh_upload_validation.txt` | инварианты загруженного Unity mesh |
| `mesh_geometry_validation.txt`, `mesh_quads.txt` | геометрия quad для offline audit |
| `render_audit.txt` | renderer/chunk inventory |
| `performance_audit.txt` | generation, meshing, draws и triangles |
| `texture_audit.txt` | прозрачность selected texture slices |

Файлы записываются в рабочий каталог exe и включаются в
`LestingCraft-Screenshot`, если workflow их предусмотрел.

## Артефакты

- `LestingCraft-Windows` — полный StandaloneWindows64 build.
- `LestingCraft-Screenshot` — screenshots, status, diagnostics и audits.

Зелёный CI подтверждает сборку и выполнение diagnostic runner. Метрики
`frameMs` из screenshot mode не являются нормальным игровым FPS/GPU proof;
для производительности нужен отдельный Windows profile без diagnostic overhead.
