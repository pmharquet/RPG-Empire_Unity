using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Image d'une zone de la carte, à un pixel par pixel d'art, gardée dans TestResults/captures.</summary>
    internal sealed class ZonePhoto
    {
        private static readonly Color32 Hole = new Color32(255, 0, 255, 255);

        // Au Port, de 12 à 16 % avec les ombres du soleil, moins de 0,5 % sans elles.
        private const float SmallestShade = 0.05f;

        private readonly string _name;
        private readonly Color32[] _pixels;

        private ZonePhoto(string name, Color32[] pixels)
        {
            _name = name;
            _pixels = pixels;
        }

        /// <summary>Une image noire ou vide ne prouve rien : à vérifier avant tout le reste.</summary>
        public bool IsUniform => _pixels.All(pixel => pixel.Equals(_pixels[0]));

        /// <summary>
        /// Rend tout de suite, sans attendre la fin de l'image : WaitForEndOfFrame n'est jamais appelé en batchmode.
        /// </summary>
        public static ZonePhoto Take(TileArea area, string name)
        {
            int width = area.Width * MapPosition.PixelsPerTile;
            int height = area.Height * MapPosition.PixelsPerTile;
            var image = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var camera = new GameObject("Photo").AddComponent<Camera>();
            try
            {
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Hole;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                WorldProjection.Configure(camera, width, height);
                camera.transform.position = WorldProjection.CameraPosition(area.Center);

                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = image };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    throw new InvalidOperationException("Le rendu à la demande exige URP.");
                }

                RenderPipeline.SubmitRenderRequest(camera, request);
                return new ZonePhoto(name, CaptureFile.Save(image, name));
            }
            finally
            {
                Object.Destroy(camera.gameObject);
                Object.Destroy(image);
            }
        }

        /// <summary>Le décor couvre toute la zone, et l'image n'est pas noire.</summary>
        public void AssertComplete()
        {
            Assert.That(IsUniform, Is.False, $"{_name} : image vide.");
            Assert.That(_pixels.Count(pixel => pixel.Equals(Hole)), Is.Zero, $"{_name} : pixels sans décor.");
        }

        /// <summary>
        /// Le soleil porte des ombres, absentes de la même vue sans soleil. Ailleurs, les deux images sont égales.
        /// </summary>
        public void AssertShadedUnlike(ZonePhoto neutral)
        {
            int darker = _pixels.Where((pixel, i) => neutral._pixels[i].g - pixel.g > 8).Count();
            Assert.That(
                darker / (float)_pixels.Length,
                Is.GreaterThan(SmallestShade),
                $"{_name} : part à l'ombre, comparée à {neutral._name}.");
        }
    }
}
