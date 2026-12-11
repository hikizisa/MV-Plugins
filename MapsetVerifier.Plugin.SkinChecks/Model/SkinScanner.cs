using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MapsetVerifier.Parser.Objects;

namespace MapsetVerifier.Plugin.SkinChecks.Model
{
    public static class SkinScanner
    {
        public static List<SkinAssetInfo> GetSkinAssets(BeatmapSet beatmapSet)
        {
            var assets = new List<SkinAssetInfo>();
            if (string.IsNullOrEmpty(beatmapSet.SongPath) || !Directory.Exists(beatmapSet.SongPath))
                return assets;

            try
            {
                var files = Directory.GetFiles(beatmapSet.SongPath, "*.*", SearchOption.TopDirectoryOnly);
                foreach (var file in files)
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg")
                    {
                        assets.Add(new SkinAssetInfo(file, beatmapSet.SongPath));
                    }
                }
            }
            catch
            {
                // Directory access issue
            }

            return assets;
        }
    }
}
