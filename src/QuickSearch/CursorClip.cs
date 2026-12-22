using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace QuickSearch
{
    /// <summary>
    /// Keeps the mouse cursor inside the loot card while the card's cursor is up (Windows
    /// ClipCursor; Unity can only confine to the whole window). Released whenever the cursor goes
    /// away, the card closes, the game loses focus or the plugin unloads, so the cursor is never
    /// left trapped.
    /// </summary>
    internal static class CursorClip
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X, Y;
        }

        [DllImport("user32.dll")]
        private static extern bool ClipCursor(ref RECT rect);

        [DllImport("user32.dll", EntryPoint = "ClipCursor")]
        private static extern bool ClipCursorRelease(IntPtr rect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        private static extern bool GetClipCursor(out RECT rect);

        private static bool _reported;

        /// <summary>Report again for the next card (diagnostics).</summary>
        public static void ReportNext()
        {
            _reported = false;
        }

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr window, ref POINT point);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out RECT rect);

        private static bool _clipped;
        private static RECT _last;

        /// <summary>Confine to a rectangle in Unity screen pixels (origin bottom left of the game's view).</summary>
        public static void Confine(Rect screen)
        {
            try
            {
                IntPtr window = GetActiveWindow();
                if (window == IntPtr.Zero || !Application.isFocused || !GetClientRect(window, out RECT client))
                {
                    Release();
                    return;
                }
                var origin = new POINT();
                if (!ClientToScreen(window, ref origin))
                {
                    Release();
                    return;
                }
                int height = client.Bottom - client.Top;
                var rect = new RECT
                {
                    Left = origin.X + UMath.FloorToInt(UMath.XMin(screen)),
                    Right = origin.X + UMath.CeilToInt(UMath.XMax(screen)),
                    Top = origin.Y + UMath.FloorToInt(height - UMath.YMax(screen)),
                    Bottom = origin.Y + UMath.CeilToInt(height - UMath.YMin(screen))
                };
                if (rect.Right - rect.Left < 8 || rect.Bottom - rect.Top < 8)
                {
                    Release();
                    return;
                }
                // Unity confines the cursor to the game window itself (the game uses its Confined
                // mode) and re-applies that when it likes: whatever clip is in force is checked every
                // frame and the card's put back if it was replaced.
                if (_clipped && GetClipCursor(out RECT current) && Same(current, rect))
                {
                    return;
                }
                if (ClipCursor(ref rect))
                {
                    _clipped = true;
                    _last = rect;
                }
                if (!_reported && Diagnostics.Enabled)
                {
                    _reported = true;
                    GetClipCursor(out RECT held);
                    Diagnostics.Debug("Cursor kept on the card: asked " + Describe(rect) + ", holds " + Describe(held) + ", Unity lock " + Cursor.lockState + ".");
                }
            }
            catch (Exception e)
            {
                Diagnostics.Debug("Could not keep the cursor on the card: " + e.Message);
                Release();
            }
        }

        private static bool Same(RECT a, RECT b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

        private static string Describe(RECT r) => "(" + r.Left + "," + r.Top + ")-(" + r.Right + "," + r.Bottom + ")";

        public static void Release()
        {
            if (!_clipped)
            {
                return;
            }
            _clipped = false;
            try
            {
                ClipCursorRelease(IntPtr.Zero);
            }
            catch (Exception)
            {
                // Nothing more can be done; Windows frees it when the window goes.
            }
        }
    }
}
