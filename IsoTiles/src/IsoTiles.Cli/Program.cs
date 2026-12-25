using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;

namespace IsoTiles.Cli;

/// <summary>
/// Консольный клиент библиотеки IsoTiles.Core:
/// рендер тайла в PNG без графического интерфейса.
/// </summary>
public static class Program
{
    private const string HelpText =
        """
        IsoTiles — конструктор изометрических тайлов (консольный клиент над IsoTiles.Core)

        ИСПОЛЬЗОВАНИЕ:
          isotiles <команда> [аргументы] [опции]

        КОМАНДЫ:
          render <тайл.isotile.json | сцена.isoscene.json>   отрендерить тайл или сцену в PNG
            -o, --out <файл.png>       выходной файл (по умолчанию: <файл>.png)
            --width <px>               ширина картинки (по умолчанию: 512)
            --height <px>              высота картинки (по умолчанию: 512)
            --zoom <множитель>         масштаб; без опции — авто-подгонка под картинку
            --bg <цвет>                фон: "transparent", "#RRGGBB" (по умолчанию — фон тайла/сцены)
            --transparent              прозрачный фон PNG (то же, что --bg transparent)
            --grid                     нарисовать контур сетки тайла
            --explode <0..1>           «разнести» слои по высоте, чтобы увидеть структуру пирога
            --wireframe                каркасный режим: только контуры примитивов
            --rotate <0|90|180|270>    развернуть ракурс тайла или всей сцены
          info <тайл | сцена>          сводка по тайлу или сцене (слои, примитивы, клетки)
          validate <тайл | сцена>      проверить файл и сообщить о проблемах
          example <key>                записать встроенный пример-тайл или пример-сцену в новый файл
            --list                     показать все встроенные примеры и их ключи
            -o, --out <файл>           путь вывода (по умолчанию: <key>.isotile.json или <key>.isoscene.json)
          help                         показать эту справку (то же: --help, -h, F1)
          version                      показать версию (то же: --version, -v)

        ГОРЯЧИЕ КЛАВИШИ (в GUI): F1 справка, Ctrl+N/O/S новый/открыть/сохранить,
          Ctrl+E экспорт PNG, Ctrl+Z/Y отмена/повтор, Del удалить примитив,
          G сетка, +/− масштаб, R поворот примитива, T разворот ракурса,
          D копия активного тайла в сцене, стрелки — сдвиг примитива,
          Ctrl/⌘ + перетаскивание — сдвинуть тайл целиком по клеткам сцены
          (в GUI также кнопка «✥ Двигать тайл»), PgUp/PgDn — слои.

        ПРИМЕРЫ:
          isotiles example --list
          isotiles example house
          isotiles example road-scene -o road.isoscene.json
          isotiles example city-scene -o city.isoscene.json
          isotiles render house.isotile.json -o house.png --width 1024 --grid
          isotiles render road.isoscene.json --transparent --width 2048 --rotate 90
          isotiles render house.isotile.json --explode 0.7 --wireframe --zoom 0.8
          isotiles info city.isoscene.json
        """;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            return await Task.FromResult(Run(args));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка: {ex.Message}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine(HelpText);
            return args.Contains("--help") || args.Contains("-h") ? 0 : 1;
        }

        return args[0].ToLowerInvariant() switch
        {
            "help" or "--help" or "-h" => Show(HelpText, 0),
            "version" or "--version" or "-v" => Show("IsoTiles 1.0.0", 0),
            "render" => RenderCommand(args.Skip(1).ToArray()),
            "info" => InfoCommand(args.Skip(1).ToArray()),
            "validate" => ValidateCommand(args.Skip(1).ToArray()),
            "example" => ExampleCommand(args.Skip(1).ToArray()),
            _ => Unknown(args[0])
        };
    }

    private static int Show(string text, int code)
    {
        Console.WriteLine(text);
        return code;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Неизвестная команда «{command}». Введите 'isotiles help'.");
        return 1;
    }

    // ===== render =====

    private static int RenderCommand(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: isotiles render <тайл.isotile.json> [опции]");
            return 1;
        }

        var tilePath = args[0];
        string? output = null;
        var width = 512;
        var height = 512;
        double? zoom = null;
        string? bg = null;
        var grid = false;
        var wireframe = false;
        var explode = 0.0;
        var rotate = 0;

        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-o" or "--out" when i + 1 < args.Length:
                    output = args[++i];
                    break;
                case "--width" when i + 1 < args.Length && int.TryParse(args[++i], out var w):
                    width = Math.Clamp(w, 16, 8192);
                    break;
                case "--height" when i + 1 < args.Length && int.TryParse(args[++i], out var h):
                    height = Math.Clamp(h, 16, 8192);
                    break;
                case "--zoom" when i + 1 < args.Length && double.TryParse(args[++i], System.Globalization.CultureInfo.InvariantCulture, out var z):
                    zoom = Math.Clamp(z, 0.05, 16);
                    break;
                case "--bg" when i + 1 < args.Length:
                    bg = args[++i];
                    break;
                case "--transparent":
                    bg = "transparent";
                    break;
                case "--grid":
                    grid = true;
                    break;
                case "--wireframe":
                    wireframe = true;
                    break;
                case "--explode" when i + 1 < args.Length && double.TryParse(args[++i], System.Globalization.CultureInfo.InvariantCulture, out var e):
                    explode = Math.Clamp(e, 0, 1);
                    break;
                case "--rotate" when i + 1 < args.Length && int.TryParse(args[++i], out var r):
                    if (r % 90 != 0)
                    {
                        Console.Error.WriteLine("--rotate принимает только 0, 90, 180 или 270.");
                        return 1;
                    }
                    rotate = ((r % 360) + 360) % 360;
                    break;
                default:
                    Console.Error.WriteLine($"Неизвестная опция «{args[i]}». Введите 'isotiles help'.");
                    return 1;
            }
        }

        var isScene = SceneSerializer.LooksLikeScene(tilePath);
        SceneDocument? scene = null;
        TileDocument? document = null;
        if (isScene)
            scene = SceneSerializer.Load(tilePath);
        else
            document = TileSerializer.Load(tilePath);

        output ??= tilePath.EndsWith(TileSerializer.FileExtension, StringComparison.OrdinalIgnoreCase)
            || tilePath.EndsWith(SceneSerializer.FileExtension, StringComparison.OrdinalIgnoreCase)
            ? Path.ChangeExtension(tilePath, ".png")
            : tilePath + ".png";

        // масштаб: задан явно (--zoom) или авто-подгонка под картинку
        if (scene != null)
            zoom ??= TileRenderer.CalculateFitZoom(scene, width, height, explode);
        else
            zoom ??= TileRenderer.CalculateFitZoom(document!, width, height, explode);

        var renderOptions = new RenderOptions
        {
            PixelWidth = width,
            PixelHeight = height,
            Zoom = zoom ?? 1,
            Background = bg ?? (scene?.Background ?? document!.Background),
            ShowGrid = grid,
            Wireframe = wireframe,
            Explode = explode,
            Rotation = rotate
        };

        var png = scene != null
            ? TileRenderer.RenderToPng(scene, renderOptions)
            : TileRenderer.RenderToPng(document!, renderOptions);

        File.WriteAllBytes(output, png);
        if (scene != null)
        {
            Console.WriteLine($"Отрендерена сцена «{scene.Name}» (тайлов: {scene.Placements.Count}, примитивов: {scene.CountShapes()})");
        }
        else
        {
            Console.WriteLine($"Отрендерен тайл «{document!.Name}» (слоёв: {document.Layers.Count}, примитивов: {document.CountShapes()})");
        }
        Console.WriteLine($"  → {Path.GetFullPath(output)} ({png.Length:N0} байт, {width}×{height}, ракурс {rotate}°, фон {(renderOptions.Background.Equals("transparent", StringComparison.OrdinalIgnoreCase) ? "прозрачный" : renderOptions.Background)})");
        return 0;
    }

    // ===== info =====

    private static int InfoCommand(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: isotiles info <тайл.isotile.json | сцена.isoscene.json>");
            return 1;
        }

        if (SceneSerializer.LooksLikeScene(args[0]))
        {
            var scene = SceneSerializer.Load(args[0]);
            var (minX, minY, maxX, maxY) = scene.Bounds();
            Console.WriteLine($"Сцена    : {scene.Name}");
            Console.WriteLine($"Фон      : {scene.Background}");
            Console.WriteLine($"Тайлов   : {scene.Placements.Count}, слоёв: {scene.CountLayers()}, примитивов: {scene.CountShapes()}");
            Console.WriteLine($"Границы  : клетки X {minX}..{maxX}, Y {minY}..{maxY}");
            Console.WriteLine();

            for (var i = 0; i < scene.Placements.Count; i++)
            {
                var placement = scene.Placements[i];
                Console.WriteLine($"  [{i + 1}] {placement.Tile.Name} — клетка ({placement.GridX}; {placement.GridY}), поворот {placement.Rotation}°, слоёв: {placement.Tile.Layers.Count}");
            }
            return 0;
        }

        var doc = TileSerializer.Load(args[0]);
        Console.WriteLine($"Тайл     : {doc.Name}");
        Console.WriteLine($"Фон      : {doc.Background}");
        Console.WriteLine($"Слоёв    : {doc.Layers.Count}, примитивов: {doc.CountShapes()}");
        Console.WriteLine();

        for (var i = 0; i < doc.Layers.Count; i++)
        {
            var layer = doc.Layers[i];
            var visible = layer.IsVisible ? "видим" : "скрыт";
            Console.WriteLine($"  [{i}] {layer.Name,-15} высота {layer.Elevation,-5:0.00} {visible,-6} примитивов: {layer.Shapes.Count}");
            foreach (var shape in layer.Shapes)
            {
                Console.WriteLine($"        {shape.Kind,-8} \"{shape.Name}\" заливка={shape.Fill} контур={shape.Stroke}");
            }
        }
        return 0;
    }

    // ===== validate =====

    private static int ValidateCommand(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: isotiles validate <тайл.isotile.json | сцена.isoscene.json>");
            return 1;
        }

        var problems = new List<string>();

        try
        {
            if (SceneSerializer.LooksLikeScene(args[0]))
            {
                var scene = SceneSerializer.Load(args[0]);
                if (scene.Placements.Count == 0)
                    problems.Add("В сцене нет ни одного тайла.");

                var occupied = new Dictionary<(int X, int Y), int>();
                for (var i = 0; i < scene.Placements.Count; i++)
                {
                    var placement = scene.Placements[i];
                    if (occupied.TryGetValue((placement.GridX, placement.GridY), out var other))
                        problems.Add($"Клетка ({placement.GridX}; {placement.GridY}) занята тайлами [{other + 1}] и [{i + 1}].");
                    else
                        occupied[(placement.GridX, placement.GridY)] = i;

                    var prefix = $"Тайл [{i + 1}] «{placement.Tile.Name}» (клетка {placement.GridX};{placement.GridY}): ";
                    if (placement.Tile.Layers.Count == 0)
                        problems.Add(prefix + "в тайле нет ни одного слоя.");
                    ValidateTileShapes(placement.Tile, problems, prefix);
                }
            }
            else
            {
                var doc = TileSerializer.Load(args[0]);
                if (doc.Layers.Count == 0)
                    problems.Add("В тайле нет ни одного слоя.");
                ValidateTileShapes(doc, problems, string.Empty);
            }
        }
        catch (Exception ex)
        {
            problems.Insert(0, ex.Message);
        }

        if (problems.Count == 0)
        {
            Console.WriteLine("OK — проблем не найдено.");
            return 0;
        }

        Console.WriteLine($"Найдено проблем: {problems.Count}");
        foreach (var problem in problems)
            Console.WriteLine($"  ! {problem}");
        return 2;
    }

    private static void ValidateTileShapes(TileDocument doc, List<string> problems, string prefix)
    {
        foreach (var layer in doc.Layers)
        {
            if (layer.Elevation < 0)
                problems.Add($"{prefix}Слой «{layer.Name}»: отрицательная высота {layer.Elevation}.");

            foreach (var shape in layer.Shapes.OfType<PolygonShape>())
            {
                if (shape.Points.Count < 3 && shape.StrokeThickness > 0)
                    problems.Add($"{prefix}Слой «{layer.Name}», полигон «{shape.Name}»: меньше 3 точек.");
                foreach (var p in shape.Points)
                {
                    if (p.X < -2 || p.X > 3 || p.Y < -2 || p.Y > 3)
                        problems.Add($"{prefix}Слой «{layer.Name}», полигон «{shape.Name}»: точка ({p.X:0.##};{p.Y:0.##}) далеко за пределами тайла 1x1.");
                }
            }

            foreach (var box in layer.Shapes.OfType<BoxShape>())
            {
                if (box.Width <= 0 || box.Depth <= 0 || box.Height < 0)
                    problems.Add($"{prefix}Слой «{layer.Name}», куб «{box.Name}»: неположительные размеры.");
                if (box.Height > 2)
                    problems.Add($"{prefix}Слой «{layer.Name}», куб «{box.Name}»: подозрительно большая высота {box.Height} (>2).");
            }

            foreach (var ellipse in layer.Shapes.OfType<EllipseShape>())
            {
                if (ellipse.RadiusX <= 0 || ellipse.RadiusY <= 0)
                    problems.Add($"{prefix}Слой «{layer.Name}», эллипс «{ellipse.Name}»: неположительный радиус.");
            }
        }
    }

    // ===== example =====

    private static int ExampleCommand(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: isotiles example <key> [-o файл.isotile.json | файл.isoscene.json]");
            Console.Error.WriteLine($"Ключи тайлов: {SampleCatalog.KeyList}");
            Console.Error.WriteLine($"Ключи сцен: {SampleScenes.KeyList}");
            return 1;
        }

        var kind = args[0];
        if (kind is "--list" or "list" or "-l")
        {
            foreach (var group in SampleCatalog.All.GroupBy(x => x.Category))
            {
                Console.WriteLine($"{group.Key}:");
                foreach (var tile in group)
                    Console.WriteLine($"  {tile.Key,-14} {tile.Title}");
            }
            Console.WriteLine("Сцены:");
            foreach (var sampleScene in SampleScenes.All)
                Console.WriteLine($"  {sampleScene.Key,-14} {sampleScene.Title}");
            return 0;
        }

        string? output = null;

        for (var i = 1; i < args.Length; i++)
        {
            if (args[i] is "-o" or "--out" && i + 1 < args.Length)
                output = args[++i];
        }

        var sceneSample = SampleScenes.Find(kind);
        if (sceneSample != null)
        {
            var scene = sceneSample.Create();
            output ??= $"{sceneSample.Key}{SceneSerializer.FileExtension}";
            SceneSerializer.Save(scene, output);
            Console.WriteLine($"Пример-сцена «{scene.Name}» (тайлов: {scene.Placements.Count}) сохранена → {Path.GetFullPath(output)}");
            Console.WriteLine($"Попробуйте: isotiles render \"{output}\" --grid");
            return 0;
        }

        var sample = SampleCatalog.Find(kind);
        if (sample == null)
        {
            Console.Error.WriteLine($"Неизвестный пример «{kind}».");
            Console.Error.WriteLine($"Доступные ключи тайлов: {SampleCatalog.KeyList}");
            Console.Error.WriteLine($"Доступные ключи сцен: {SampleScenes.KeyList}");
            return 1;
        }

        var doc = sample.Create();
        output ??= $"{sample.Key}{TileSerializer.FileExtension}";
        TileSerializer.Save(doc, output);
        Console.WriteLine($"Пример-тайл «{doc.Name}» сохранён → {Path.GetFullPath(output)}");
        Console.WriteLine($"Попробуйте: isotiles render \"{output}\" --grid");
        return 0;
    }
}
