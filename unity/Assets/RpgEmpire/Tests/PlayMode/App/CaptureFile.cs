using System.IO;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Images gardées dans TestResults/captures.</summary>
    internal static class CaptureFile
    {
        public static Color32[] Save(RenderTexture image, string name)
        {
            var copy = new Texture2D(image.width, image.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = image;
                copy.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                copy.Apply();
                string folder = Path.Combine(Application.dataPath, "../TestResults/captures");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, $"{name}.png"), copy.EncodeToPNG());
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(copy);
            }
        }
    }
}
