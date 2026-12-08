using OpenTK;
using System;

namespace StorybrewEditor.Storyboarding
{
    /// <summary>
    /// An allocation-free copy of <see cref="StorybrewCommon.Util.OrientedBoundingBox"/> for the editor's per-frame statistics.
    /// It performs the same operations in the same order, so results are identical.
    /// </summary>
    public readonly struct OrientedBoundingBoxValue
    {
        private readonly Vector2 corner0, corner1, corner2, corner3;
        private readonly Vector2 axis0, axis1;
        private readonly double origin0, origin1;

        public OrientedBoundingBoxValue(Vector2 position, Vector2 origin, double width, double height, double angle)
        {
            var unitRight = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
            var unitUp = new Vector2((float)-Math.Sin(angle), (float)Math.Cos(angle));
            var right = unitRight * (float)(width - origin.X);
            var up = unitUp * (float)(height - origin.Y);
            var left = unitRight * -origin.X;
            var down = unitUp * -origin.Y;

            corner0 = position + left + down;
            corner1 = position + right + down;
            corner2 = position + right + up;
            corner3 = position + left + up;

            axis0 = corner1 - corner0;
            axis1 = corner3 - corner0;

            axis0 /= axis0.LengthSquared;
            origin0 = Vector2.Dot(corner0, axis0);

            axis1 /= axis1.LengthSquared;
            origin1 = Vector2.Dot(corner0, axis1);
        }

        public OrientedBoundingBoxValue(Box2 box)
            : this(new Vector2(box.Left, box.Top), Vector2.Zero, box.Width, box.Height, 0)
        {
        }

        public Box2 GetAABB()
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            include(corner0, ref minX, ref maxX, ref minY, ref maxY);
            include(corner1, ref minX, ref maxX, ref minY, ref maxY);
            include(corner2, ref minX, ref maxX, ref minY, ref maxY);
            include(corner3, ref minX, ref maxX, ref minY, ref maxY);
            return new Box2(minX, minY, maxX, maxY);
        }

        private static void include(Vector2 corner, ref float minX, ref float maxX, ref float minY, ref float maxY)
        {
            minX = Math.Min(minX, corner.X);
            maxX = Math.Max(maxX, corner.X);
            minY = Math.Min(minY, corner.Y);
            maxY = Math.Max(maxY, corner.Y);
        }

        public bool Intersects(in OrientedBoundingBoxValue other)
            => intersects1Way(other) && other.intersects1Way(this);

        private bool intersects1Way(in OrientedBoundingBoxValue other)
            => projectionOverlaps(other, axis0, origin0) && projectionOverlaps(other, axis1, origin1);

        private static bool projectionOverlaps(in OrientedBoundingBoxValue other, Vector2 axis, double origin)
        {
            var t = Vector2.Dot(other.corner0, axis);
            var tMin = t;
            var tMax = t;

            t = Vector2.Dot(other.corner1, axis);
            if (t < tMin) tMin = t;
            else if (t > tMax) tMax = t;

            t = Vector2.Dot(other.corner2, axis);
            if (t < tMin) tMin = t;
            else if (t > tMax) tMax = t;

            t = Vector2.Dot(other.corner3, axis);
            if (t < tMin) tMin = t;
            else if (t > tMax) tMax = t;

            return !((tMin > 1 + origin) || (tMax < origin));
        }
    }
}
