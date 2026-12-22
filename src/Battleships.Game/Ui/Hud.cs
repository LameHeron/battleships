using System.Text;
using Battleships.Engine.Rendering;
using Brutal.ImGuiApi;
using Brutal.Numerics;

namespace Battleships.Game.Ui;

/// <summary>Text and buttons over the 3D view.</summary>
internal static class Hud
{
    private const ImGuiWindowFlags Panel =
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings;

    private const float FieldWidth = 330;

    public static bool IsPointerOverUi => ImGui.GetIO().WantCaptureMouse;

    public static void ApplyStyle()
    {
        ImGui.StyleColorsDark();
        var style = ImGui.GetStyle();
        style.FontSizeBase = 20;
        style.WindowRounding = 8;
        style.FrameRounding = 6;
        style.WindowBorderSize = 0;
        style.WindowPadding = new float2(18, 12);
        style.FramePadding = new float2(20, 10);
        style.ItemSpacing = new float2(12, 6);
    }

    public static void Title(string title, string details)
    {
        ImGui.SetNextWindowPos(new float2(ImGui.GetIO().DisplaySize.X / 2, 14), ImGuiCond.Always, new float2(0.5f, 0));
        ImGui.SetNextWindowBgAlpha(0.6f);
        if (ImGui.Begin("Title"u8, Panel | ImGuiWindowFlags.NoInputs))
        {
            var width = Math.Max(ImGui.CalcTextSize(title).X * 1.5f, ImGui.CalcTextSize(details).X);
            ImGui.PushFont(default, 30);
            Centered(title, width);
            ImGui.PopFont();
            Centered(details, width);
        }

        ImGui.End();
    }

    public static bool BeginButtons()
    {
        var size = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowPos(new float2(size.X / 2, size.Y - 14), ImGuiCond.Always, new float2(0.5f, 1));
        ImGui.SetNextWindowBgAlpha(0.6f);
        return ImGui.Begin("Buttons"u8, Panel);
    }

    public static bool Button(string text, bool enabled = true)
    {
        ImGui.BeginDisabled(!enabled);
        var clicked = ImGui.Button(text);
        ImGui.EndDisabled();
        ImGui.SameLine();
        return clicked;
    }

    public static void EndButtons() => ImGui.End();

    /// <summary>A panel in the middle of the window for a column of <see cref="ListButton"/>.</summary>
    public static bool BeginList(string title)
    {
        ImGui.SetNextWindowPos(ImGui.GetIO().DisplaySize / 2, ImGuiCond.Always, new float2(0.5f, 0.5f));
        ImGui.SetNextWindowBgAlpha(0.85f);
        var visible = ImGui.Begin("List"u8, Panel);
        ImGui.Text(title);
        return visible;
    }

    /// <param name="id">Tells apart buttons with the same text.</param>
    public static bool ListButton(string text, ulong id) =>
        ImGui.Button($"{text}##{id}", new float2(360, 0));

    public static void EndList() => ImGui.End();

    public static void Text(string text) => ImGui.Text(text);

    public static void Note(string text)
    {
        ImGui.PushFont(default, 15);
        ImGui.Text(text);
        ImGui.PopFont();
    }

    /// <summary>Large text with room for a <see cref="RowButton"/> after it.</summary>
    public static void Code(string text)
    {
        ImGui.PushFont(default, 30);
        ImGui.Text(text);
        ImGui.PopFont();
        ImGui.SameLine(FieldWidth + 30);
    }

    /// <param name="buffer">Text that ends with a zero byte.</param>
    public static void TextField(string id, byte[] buffer)
    {
        ImGui.SetNextItemWidth(FieldWidth);
        ImGui.InputText($"##{id}", buffer, ImGuiInputTextFlags.CharsUppercase);
        ImGui.SameLine(FieldWidth + 30);
    }

    public static bool RowButton(string text) => ImGui.Button(text, new float2(110, 0));

    public static string TextOf(byte[] buffer) =>
        Encoding.ASCII.GetString(buffer, 0, Math.Max(0, Array.IndexOf(buffer, (byte)0)));

    public static void CopyText(string text) => ImGui.SetClipboardText(text);

    /// <summary>Replaces the text of a field with the clipboard's text.</summary>
    public static void PasteText(byte[] buffer)
    {
        var text = ImGui.GetClipboardText().ToString().Trim();
        Array.Clear(buffer);
        Encoding.ASCII.GetBytes(text.AsSpan(0, Math.Min(text.Length, buffer.Length - 1)), buffer);
    }

    /// <summary>Text centered on a window position from (0, 0) to (1, 1), behind the panels.</summary>
    public static void Label(float2 position, string text)
    {
        var point = position * ImGui.GetIO().DisplaySize - ImGui.CalcTextSize(text) / 2;
        var list = ImGui.GetBackgroundDrawList();
        list.AddText(point + new float2(1, 1), new ImColor8(0, 0, 0, 200), text);
        list.AddText(point, new ImColor8(255, 255, 255, 255), text);
    }

    /// <summary>Fills the window with a plain color and shows an image in the middle, half as wide as the window.</summary>
    public static void FullScreenImage(Image image, float opacity)
    {
        var size = ImGui.GetIO().DisplaySize;
        var half = new float2(size.X, size.X * image.Height / image.Width) / 4;
        var list = ImGui.GetBackgroundDrawList();
        list.AddRectFilled(new float2(0, 0), size, new ImColor8(12, 16, 20, 255));
        list.AddImage(image.Texture, size / 2 - half, size / 2 + half, new float2(0, 0), new float2(1, 1),
            new ImColor8(255, 255, 255, (byte)(255 * opacity)));
    }

    private static void Centered(string text, float width)
    {
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, (width - ImGui.CalcTextSize(text).X) / 2));
        ImGui.Text(text);
    }
}
