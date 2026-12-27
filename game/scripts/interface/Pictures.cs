using System.Globalization;
using System.Text;
using Godot;
using TrainYourAI.Simulation.Hardware;

namespace TrainYourAI.Game;

/// <summary>Drawn pictures of the parts and icons. They are written as SVG and turned into textures once.</summary>
public static class Pictures
{
    private const string Dark = "#15181d";
    private const string Metal = "#aeb4bd";
    private const string Contact = "#d5a93b";
    private const int PartHeight = 108;

    private static readonly Dictionary<string, Texture2D> Textures = [];

    public static Texture2D GetIcon(InterfacePageId page) => GetIcon(page switch
    {
        InterfacePageId.Training => "<path d='M4 26l8-9 6 5L30 7'/><path d='M22 7h8v8'/>",
        InterfacePageId.Machines => "<rect x='4' y='5' width='26' height='10' rx='2.5'/><rect x='4' y='19' width='26' height='10' rx='2.5'/><path d='M9 10h.01M9 24h.01M19 10h6M19 24h6'/>",
        InterfacePageId.Tokenizer => "<rect x='3' y='10' width='12' height='14' rx='3'/><rect x='19' y='10' width='12' height='14' rx='3'/><path d='M15 17h4'/>",
        InterfacePageId.Models => "<path d='M17 3l12 6.5v14L17 30 5 23.500V9.500z'/><path d='M5 9.500l12 6.500 12-6.500M17 16v14'/>",
        InterfacePageId.Market => "<path d='M4 13l3-8h20l3 8'/><path d='M4 13a4.300 4.300 0 0 0 8.700 0 4.300 4.300 0 0 0 8.600 0 4.300 4.300 0 0 0 8.700 0'/><path d='M7 18v11h20V18'/>",
        InterfacePageId.Chat => "<path d='M7 5h20a4 4 0 0 1 4 4v11a4 4 0 0 1-4 4H16l-8 6v-6H7a4 4 0 0 1-4-4V9a4 4 0 0 1 4-4z'/>",
        _ => "<path d='M6 11h22l-2 18H8z'/><path d='M12 14V9a5 5 0 0 1 10 0v5'/>",
    });

    public static Texture2D ThumbUp => GetIcon("<path d='M11 15v14H5V15zM11 27l3 2h10a3 3 0 0 0 3-2.500l2-9A3 3 0 0 0 26 14h-7l1-7a3 3 0 0 0-5.500-1.500L11 15'/>");

    public static Texture2D ThumbDown => GetIcon("<path d='M11 19V5H5v14zM11 7l3-2h10a3 3 0 0 1 3 2.500l2 9a3 3 0 0 1-3 3.500h-7l1 7a3 3 0 0 1-5.500 1.500L11 19'/>");

    public static Texture2D GetPart(PartInfo part)
    {
        int variant = part.Id.Kind switch
        {
            PartKinds.Gpu => part.Id.Tier < 3 ? 1 : part.Id.Tier < 8 ? 2 : 3,
            PartKinds.Board => part.Slots,
            _ => 0,
        };
        string key = $"{part.Id.Kind} {part.Id.Brand} {variant}";
        if (!Textures.TryGetValue(key, out Texture2D? texture))
        {
            (int width, string content) = DrawPart(part.Id.Kind, part.Id.Brand, part.Brand.Color, variant);
            Textures[key] = texture = Create($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{PartHeight}' viewBox='0 0 {width} {PartHeight}'>{content}</svg>", 3);
        }

        return texture;
    }

    private static Texture2D GetIcon(string content)
    {
        if (!Textures.TryGetValue(content, out Texture2D? texture))
        {
            Textures[content] = texture = Create(
                "<svg xmlns='http://www.w3.org/2000/svg' width='34' height='34' viewBox='0 0 34 34'>"
                + $"<g fill='none' stroke='#ffffff' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{content}</g></svg>", 4);
        }

        return texture;
    }

    private static ImageTexture Create(string svg, float scale)
    {
        var image = new Image();
        Error error = image.LoadSvgFromString(svg, scale);
        if (error != Error.Ok)
        {
            throw new InvalidOperationException($"Picture cannot be drawn: {error}");
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static (int Width, string Content) DrawPart(string kind, int brand, string color, int variant)
    {
        switch (kind)
        {
            case PartKinds.Gpu:
            {
                int width = 80 + variant * 62;
                string fans = string.Concat(Enumerable.Range(0, variant).Select(index => DrawFan(52 + index * 66, 48, 28, color)));
                return (width, $"<path d='M8 4h6v96H8z' fill='{Metal}'/><rect x='14' y='10' width='{width - 24}' height='76' rx='7' fill='{color}'/>"
                    + $"<rect x='20' y='16' width='{width - 36}' height='64' rx='4' fill='{Dark}' opacity='.5'/>{fans}<path d='M34 86h70v10H34z' fill='{Contact}'/>");
            }

            case PartKinds.Case:
                return (110, $"<rect x='16' y='4' width='78' height='100' rx='6' fill='{color}'/><rect x='24' y='14' width='46' height='80' rx='3' fill='{Dark}' opacity='.75'/>"
                    + DrawFan(47, 36, 16, color) + DrawFan(47, 74, 16, color)
                    + $"<circle cx='82' cy='18' r='4' fill='{Dark}'/><path d='M78 32h8M78 40h8' stroke='{Dark}' stroke-width='3'/>");
            case PartKinds.Board:
            {
                string slots = string.Concat(Enumerable.Range(0, variant).Select(index => $"<path d='M22 {64 + index * 10}h66' stroke='{Dark}' stroke-width='5'/>"));
                return (120, $"<rect x='10' y='4' width='100' height='100' rx='4' fill='{color}'/><rect x='34' y='18' width='30' height='30' fill='{Metal}'/>"
                    + $"<path d='M76 14v42M84 14v42' stroke='{Dark}' stroke-width='5'/>{slots}<path d='M10 14h12v26H10z' fill='{Metal}'/>");
            }

            case PartKinds.Cpu:
                return (108, $"<rect x='9' y='9' width='90' height='90' rx='4' fill='#3f7a52'/><path d='M14 14h12v5H19v7h-5z' fill='{Contact}'/><rect x='22' y='22' width='64' height='64' rx='6' fill='{Metal}'/>"
                    + $"<rect x='34' y='36' width='40' height='7' fill='{color}'/><path d='M34 54h40M34 63h26' stroke='#737a85' stroke-width='4'/>");
            case PartKinds.Cooler when brand == 1:
                return (108, $"<rect x='6' y='8' width='96' height='42' rx='5' fill='{Dark}' stroke='#4a505a'/>" + DrawFan(32, 29, 18, color) + DrawFan(76, 29, 18, color)
                    + $"<path d='M36 50q0 20 10 26M72 50q0 20-10 26' stroke='#474d57' stroke-width='6' fill='none'/><circle cx='54' cy='84' r='18' fill='{Dark}' stroke='{color}' stroke-width='5'/>");
            case PartKinds.Cooler:
            {
                string fins = string.Concat(Enumerable.Range(0, 10).Select(index => $"<path d='M12 {14 + index * 6}h84' stroke='#7b828d'/>"));
                return (108, $"<path d='M12 10h84v66H12z' fill='{Metal}'/>{fins}" + DrawFan(54, 43, 28, color) + "<path d='M36 76v18h36V76' fill='#b87b52'/>");
            }

            case PartKinds.Ram:
                return (170, string.Concat(Enumerable.Range(0, 2).Select(index =>
                    $"<g transform='translate(0 {index * 46})'><path d='M8 12h154v32H8z' fill='{Dark}'/><path d='M8 8h154v20H8z' fill='{color}'/><path d='M14 44h66v6H14zM88 44h68v6H88z' fill='{Contact}'/></g>")));
            case PartKinds.Ssd:
                return (170, $"<rect x='8' y='32' width='154' height='44' rx='4' fill='#2f6b57'/><rect x='26' y='38' width='42' height='32' rx='2' fill='{Dark}'/><rect x='76' y='38' width='42' height='32' rx='2' fill='{Dark}'/>"
                    + $"<rect x='26' y='50' width='92' height='8' fill='{color}'/><path d='M152 36h10v36h-10z' fill='{Contact}'/>");
            default:
                return (150, $"<rect x='8' y='10' width='112' height='86' rx='5' fill='{Dark}' stroke='#4a505a' stroke-width='2'/>" + DrawFan(64, 53, 34, color)
                    + $"<path d='M120 34h14v8h-14M120 50h18v8h-18M120 66h14v8h-14' fill='{color}'/>");
        }
    }

    private static string DrawFan(double x, double y, double radius, string color)
    {
        var fan = new StringBuilder();
        fan.Append(CultureInfo.InvariantCulture, $"<circle cx='{x}' cy='{y}' r='{radius}' fill='{Dark}' stroke='#4a505a'/>");
        for (int angle = 0; angle < 360; angle += 60)
        {
            fan.Append(CultureInfo.InvariantCulture, $"<path d='M{x} {y}q{radius * 0.14:0.00} {-radius * 0.64:0.00} {radius * 0.5:0.00} {-radius * 0.82:0.00}l{radius * 0.25:0.00} {radius * 0.25:0.00}q{-radius * 0.36:0.00} {radius * 0.14:0.00} {-radius * 0.75:0.00} {radius * 0.57:0.00}' fill='#474d57' transform='rotate({angle} {x} {y})'/>");
        }

        fan.Append(CultureInfo.InvariantCulture, $"<circle cx='{x}' cy='{y}' r='{radius * 0.25:0.00}' fill='{color}'/>");
        return fan.ToString();
    }
}
