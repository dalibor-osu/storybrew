namespace StorybrewCommon.Storyboarding
{
    public class OsbAnimation : OsbSprite
    {
        public int FrameCount;
        public double FrameDelay;
        public OsbLoopType LoopType;
        public double LoopDuration => FrameCount * FrameDelay;
        public double AnimationEndTime => (LoopType == OsbLoopType.LoopOnce) ? StartTime + LoopDuration : EndTime;

        public override string GetTexturePathAt(double time)
        {
            var frame = GetFrameAt(time);
            var texturePath = TexturePath;

            // Frame paths are built once: the editor asks for them on every frame it draws
            var cache = framePathCache;
            if (cache == null || !ReferenceEquals(cache.TexturePath, texturePath) || cache.Paths.Length != FrameCount)
            {
                if (FrameCount <= 0 || FrameCount > 65536)
                    return buildFramePath(texturePath, frame);
                framePathCache = cache = new FramePathCache(texturePath, new string[FrameCount]);
            }
            if (frame >= cache.Paths.Length)
                return buildFramePath(texturePath, frame);

            return cache.Paths[frame] ??= buildFramePath(texturePath, frame);
        }

        private FramePathCache framePathCache;
        private sealed record FramePathCache(string TexturePath, string[] Paths);

        private static string buildFramePath(string texturePath, int frame)
        {
            var dotIndex = texturePath.LastIndexOf('.');
            if (dotIndex < 0) return texturePath + frame;

            return texturePath.Substring(0, dotIndex) + frame + texturePath.Substring(dotIndex, texturePath.Length - dotIndex);
        }

        public int GetFrameAt(double time)
        {
            var frame = (time - CommandsStartTime) / FrameDelay;
            switch (LoopType)
            {
                case OsbLoopType.LoopForever:
                    frame %= FrameCount;
                    break;
                case OsbLoopType.LoopOnce:
                    frame = Math.Min(frame, FrameCount - 1);
                    break;
            }
            return Math.Max(0, (int)frame);
        }

        public IEnumerable<double> GetAnimationRepeatTimes()
        {
            var delay = FrameDelay * FrameCount;
            for (var t = CommandsStartTime; t < CommandsEndTime - delay; t += delay)
                yield return t;
        }

        protected override void WriteHeader(TextWriter writer, ExportSettings exportSettings, OsbLayer layer, StoryboardTransform transform)
        {
            writer.Write("Animation,");
            WriteHeaderCommon(writer, exportSettings, layer, transform);
            writer.WriteLine($",{FrameCount},{FrameDelay.ToString(exportSettings.NumberFormat)},{LoopType}");
        }
    }
}
