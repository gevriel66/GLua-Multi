using GLuaMulti.Models;

namespace GLuaMulti.Core;

public enum LayoutMode
{
    Auto,
    Grid,
    Cascade,
    Custom,
}

public readonly record struct Placement(int Slot, Rectangle Rect);

/// <summary>
/// Computes window rectangles for the running instances. Roblox normally clamps its outer window
/// to 816x638 (WM_GETMINMAXINFO), but SetWindowPos with SWP_NOSENDCHANGING bypasses that clamp.
/// Layouts use a practical minimum of 480x320 so grids such as 3x3 fit on a 1080p work area.
/// </summary>
public static class WindowLayout
{
    public const int MinWidth = 480;
    public const int MinHeight = 320;
    public const int CompactWidth = 640;
    public const int CompactHeight = 360;
    /// <summary>Micro Stamp: tiny 240x150 corner window (bypasses Roblox's minimum via SWP_NOSENDCHANGING).</summary>
    public const int MicroWidth = 240;
    public const int MicroHeight = 150;
    /// <summary>Turbo compact: even smaller corner window for dense multi-instance monitoring.</summary>
    public const int TurboWidth = 320;
    public const int TurboHeight = 180;

    public static LayoutMode ParseMode(string? value) => value switch
    {
        "Grid" => LayoutMode.Grid,
        "Cascade" => LayoutMode.Cascade,
        "Custom" => LayoutMode.Custom,
        _ => LayoutMode.Auto,
    };

    public static List<Placement> Compute(IReadOnlyList<int> slots, Rectangle area, AppSettings settings, out string note)
    {
        note = "";
        var result = new List<Placement>();
        int n = slots.Count;
        if (n == 0)
        {
            note = "no windows";
            return result;
        }

        int gap = Math.Clamp(settings.LayoutGap, 0, 40);
        var mode = ParseMode(settings.LayoutMode);

        if (mode == LayoutMode.Custom && settings.SavedLayout.Count > 0)
        {
            foreach (var slot in slots)
            {
                var saved = settings.SavedLayout.FirstOrDefault(r => r.Slot == slot);
                if (saved == null)
                {
                    note = $"saved layout has no position for slot {slot}";
                    return new List<Placement>();
                }
                var rect = new Rectangle(saved.X, saved.Y, Math.Max(MinWidth, saved.W), Math.Max(MinHeight, saved.H));
                result.Add(new Placement(slot, KeepVisible(rect, area)));
            }
            note = $"saved positions, {result.Count} window(s)";
            return result;
        }

        int fixedW = settings.WindowWidth > 0 ? Math.Max(MinWidth, settings.WindowWidth) : 0;
        int fixedH = settings.WindowHeight > 0 ? Math.Max(MinHeight, settings.WindowHeight) : 0;
        bool fixedSize = fixedW > 0 || fixedH > 0;

        if (mode == LayoutMode.Cascade && !fixedSize)
            return Cascade(slots, area, gap, out note);

        int cols, rows;
        if (mode == LayoutMode.Grid && settings.LayoutColumns > 0)
        {
            cols = settings.LayoutColumns;
            rows = settings.LayoutRows > 0 ? settings.LayoutRows : (int)Math.Ceiling(n / (double)cols);
        }
        else if (fixedSize)
        {
            int w = fixedW > 0 ? fixedW : Math.Max(MinWidth, area.Width / Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n))));
            int h = fixedH > 0 ? fixedH : Math.Max(MinHeight, area.Height / Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n))));
            cols = FitColumns(n, area, w, h, gap);
            if (cols == 0)
                return Cascade(slots, area, gap, out note);
            rows = (int)Math.Ceiling(n / (double)cols);
        }
        else
        {
            (cols, rows) = BestFit(n, area, gap);
            if (cols == 0)
                return Cascade(slots, area, gap, out note);
        }

        int cellW = Math.Max(1, (area.Width - gap * (cols - 1)) / cols);
        int cellH = Math.Max(1, (area.Height - gap * (rows - 1)) / rows);
        int width = fixedW > 0 ? Math.Min(fixedW, Math.Max(MinWidth, cellW)) : Math.Max(MinWidth, cellW);
        int height = fixedH > 0 ? Math.Min(fixedH, Math.Max(MinHeight, cellH)) : Math.Max(MinHeight, cellH);

        // Grid bigger than the work area: centre it and report the overflow. Roblox windows are
        // resized with SWP_NOSENDCHANGING so the practical minimum can be smaller than 816x638.
        int gridW = cols * width + gap * (cols - 1);
        int gridH = rows * height + gap * (rows - 1);
        int originX = gridW <= area.Width ? area.Left + (area.Width - gridW) / 2 : area.Left;
        int originY = gridH <= area.Height ? area.Top + (area.Height - gridH) / 2 : area.Top;
        bool overlaps = gridW > area.Width || gridH > area.Height;

        for (int i = 0; i < n; i++)
        {
            int r = i / cols, c = i % cols;
            int x = originX + c * (width + gap);
            int y = originY + r * (height + gap);
            result.Add(new Placement(slots[i], new Rectangle(x, y, width, height)));
        }

        note = $"grid {cols}x{rows}, cell {width}x{height}";
        if (overlaps) note += $" (larger than the work area - windows overlap; minimum size is {MinWidth}x{MinHeight})";
        return result;
    }

    private static int FitColumns(int n, Rectangle area, int w, int h, int gap)
    {
        int cols = Math.Max(1, (area.Width + gap) / (w + gap));
        int rows = (int)Math.Ceiling(n / (double)cols);
        return rows * h + gap * (rows - 1) <= area.Height ? cols : 0;
    }

    private static (int Cols, int Rows) BestFit(int n, Rectangle area, int gap)
    {
        int bestCols = 0, bestRows = 0;
        long bestArea = -1;
        for (int c = 1; c <= n; c++)
        {
            int r = (int)Math.Ceiling(n / (double)c);
            int cw = (area.Width - gap * (c - 1)) / c;
            int ch = (area.Height - gap * (r - 1)) / r;
            if (cw < MinWidth || ch < MinHeight) continue;
            long a = (long)cw * ch;
            if (a > bestArea)
            {
                bestArea = a;
                bestCols = c;
                bestRows = r;
            }
        }
        return (bestCols, bestRows);
    }

    private static List<Placement> Cascade(IReadOnlyList<int> slots, Rectangle area, int gap, out string note)
    {
        int offset = Math.Clamp(gap > 0 ? gap * 9 : 36, 16, 96);
        int count = slots.Count;
        int shift = offset * (count - 1);
        int w = Math.Max(MinWidth, area.Width - shift);
        int h = Math.Max(MinHeight, area.Height - shift);
        var result = new List<Placement>(count);
        for (int i = 0; i < count; i++)
            result.Add(new Placement(slots[i], new Rectangle(area.Left + i * offset, area.Top + i * offset, w, h)));
        note = $"cascade, offset {offset}px";
        return result;
    }

    private static Rectangle KeepVisible(Rectangle rect, Rectangle area)
    {
        int x = rect.Width >= area.Width
            ? area.Left
            : Math.Clamp(rect.X, area.Left, area.Right - rect.Width);
        int y = rect.Height >= area.Height
            ? area.Top
            : Math.Clamp(rect.Y, area.Top, area.Bottom - rect.Height);
        return new Rectangle(x, y, rect.Width, rect.Height);
    }
}
