using System;
using System.Drawing;

internal static class Mapping
{
    // Project pixel centers with both end pixels anchored.
    static int Scale(int value, int source, int target)
    {
        if (source <= 1) return 0;
        long offset = Math.Max(0, Math.Min(source - 1, value));
        return (int)((offset * (target - 1) + (source - 1) / 2) / (source - 1));
    }

    internal static int Find(Rectangle[] screens, Point p)
    {
        for (int i = 0; i < screens.Length; i++)
            if (screens[i].Contains(p)) return i;
        return -1;
    }

    // The pointer can advance while we check the desktop clip rectangle.
    // Remap from the original source only if still on the same destination.
    internal static bool RefreshTarget(Rectangle[] screens, Point before, Point sample,
        Point latest, int dx, int dy, int[,] offsets, ref Point target)
    {
        if (sample == latest) return true;
        if (Find(screens, sample) != Find(screens, latest)) return false;
        return TryMap(screens, before, latest, dx, dy, out target, offsets);
    }

    // Rotate each edge into the same outward-facing coordinate system.
    internal static bool TryMap(Rectangle[] screens, Point before, Point now,
                                int dx, int dy, out Point result, int[,] offsets = null)
    {
        result = now;
        int from = Find(screens, before), to = Find(screens, now);
        if (from < 0 || to < 0) return false;
        Rectangle a = screens[from];
        bool blocked = from == to;
        bool found = false;
        for (int axis = 0; axis < 2; axis++)
        {
            bool horizontal = axis == 0;
            // A queued raw packet may have no movement on the crossing axis.
            // For completed crossings the monitor transition gives direction.
            if (dx == 0 && dy == 0) return false;
            int sign = blocked ? Math.Sign(horizontal ? dx : dy)
                : (horizontal ? now.X.CompareTo(before.X) : now.Y.CompareTo(before.Y));
            if (sign == 0) continue;
            int edge = horizontal ? (sign > 0 ? a.Right : a.Left)
                                  : (sign > 0 ? a.Bottom : a.Top);
            int last = edge - (sign > 0 ? 1 : 0);
            int previous = horizontal ? before.X : before.Y;
            int current = horizontal ? now.X : now.Y;
            if (blocked && (previous != last || current != last)) continue;
            if (!blocked && (Math.Abs((long)previous - last) > 128 ||
                             Math.Abs((long)current - edge) > 128)) continue;

            int start = horizontal ? a.Top : a.Left;
            int length = horizontal ? a.Height : a.Width;
            int along = horizontal ? now.Y : now.X;
            int count = 0;
            Rectangle target = Rectangle.Empty;
            for (int i = 0; i < screens.Length; i++)
            {
                Rectangle b = screens[i];
                int near = horizontal ? (sign > 0 ? b.Left : b.Right)
                                      : (sign > 0 ? b.Top : b.Bottom);
                int low = horizontal ? b.Top : b.Left;
                int high = horizontal ? b.Bottom : b.Right;
                if (near != edge || high <= start || low >= start + length) continue;
                count++;
                if (blocked || to == i) target = b;
            }
            // Leave split edges and ambiguous corners to Windows.
            if (count != 1 || target.IsEmpty) continue;
            // The return trip must also have one unambiguous neighbor.
            for (int i = 0; i < screens.Length; i++)
            {
                if (i == from) continue;
                Rectangle b = screens[i];
                if (horizontal && (sign > 0 ? b.Right : b.Left) == edge &&
                    b.Top < target.Bottom && b.Bottom > target.Top) return false;
                if (!horizontal && (sign > 0 ? b.Bottom : b.Top) == edge &&
                    b.Left < target.Right && b.Right > target.Left) return false;
            }
            int origin = horizontal ? target.Top : target.Left;
            int size = horizontal ? target.Height : target.Width;
            if (blocked && along >= origin && along < origin + size) continue;
            if (found) return false;
            // Windows can snap to the nearest corner before WM_INPUT arrives.
            // Preserve the source height/width instead of scaling that snap.
            int sourceAlong = horizontal ? before.Y : before.X;
            if (!blocked && (sourceAlong < origin || sourceAlong >= origin + size))
                along = sourceAlong;
            int shift = offsets == null ? 0 : offsets[from, Array.IndexOf(screens, target)];
            int mapped = Scale(along - start, length, size)
                       - (int)Math.Round(shift * (size - 1) / 100.0);
            mapped = origin + Math.Max(0, Math.Min(size - 1, mapped));
            int across = blocked ? edge + (sign > 0 ? 0 : -1) : current;
            result = horizontal ? new Point(across, mapped) : new Point(mapped, across);
            found = true;
        }
        return found && result != now;
    }
}
