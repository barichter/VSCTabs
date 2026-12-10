using System;
using System.Drawing;

namespace VSCTabs
{
    internal sealed class DragGesture
    {
        private int threshold;
        private Point start;
        private Point offset;
        private bool pointerPending;
        private bool dragging;

        internal DragGesture(int threshold)
        {
            if (threshold < 1) throw new ArgumentOutOfRangeException("threshold");
            this.threshold = threshold;
        }

        internal bool PointerPending { get { return pointerPending; } }
        internal bool Dragging { get { return dragging; } }
        internal Point Offset { get { return offset; } }
        internal int Threshold { get { return threshold; } }

        internal void SetThreshold(int value)
        {
            if (value < 1) throw new ArgumentOutOfRangeException("value");
            if (threshold == value) return;
            Reset();
            threshold = value;
        }

        internal bool Begin(bool primaryButton, bool eligibleSurface, Point location, Point cursorOffset)
        {
            Reset();
            if (!primaryButton || !eligibleSurface) return false;
            start = location;
            offset = cursorOffset;
            pointerPending = true;
            return true;
        }

        internal bool Move(Point location)
        {
            if (!pointerPending) return false;
            if (!dragging)
            {
                long x = location.X - start.X;
                long y = location.Y - start.Y;
                if (x * x + y * y < (long)threshold * threshold) return false;
                dragging = true;
            }
            return true;
        }

        internal bool End()
        {
            bool pending = pointerPending;
            Reset();
            return pending;
        }

        internal void Cancel()
        {
            Reset();
        }

        private void Reset()
        {
            pointerPending = false;
            dragging = false;
            start = Point.Empty;
            offset = Point.Empty;
        }
    }

    internal static class TabReorder
    {
        internal static bool TryFinalIndex(int count, int sourceIndex, int insertionIndex,
            out int finalIndex)
        {
            finalIndex = -1;
            if (count < 1 || sourceIndex < 0 || sourceIndex >= count ||
                insertionIndex < 0 || insertionIndex > count) return false;
            finalIndex = insertionIndex > sourceIndex ? insertionIndex - 1 : insertionIndex;
            if (finalIndex >= count) finalIndex = count - 1;
            return true;
        }
    }
}
