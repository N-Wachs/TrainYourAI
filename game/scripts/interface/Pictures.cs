using Godot;

namespace TrainYourAI.Game;

/// <summary>Drawn icons. They are written as SVG and turned into textures once.</summary>
public static class Pictures
{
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
}
