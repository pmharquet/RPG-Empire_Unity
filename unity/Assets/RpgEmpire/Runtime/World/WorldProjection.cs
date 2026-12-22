using RpgEmpire.Domain.Common;
using UnityEngine;

namespace RpgEmpire.Runtime.World
{
    /// <summary>
    /// Seule conversion entre la carte logique et le monde 3D. Un point s'affiche à la ligne <c>y + z</c> : à la
    /// ligne L et à la hauteur h il se place en <c>z = L - h</c>, donc h ne change que la profondeur, la lumière
    /// et les ombres, jamais l'image.
    /// </summary>
    public static class WorldProjection
    {
        /// <summary>Distance de la caméra au point visé : assez pour des toits d'une quinzaine de tuiles.</summary>
        public const float CameraDistance = 40f;

        public const float CameraFarPlane = 80f;

        private const float Sqrt2 = 1.41421356f;

        /// <summary>Inclinaison de 45° vers le sol.</summary>
        public static Quaternion CameraRotation => Quaternion.Euler(45f, 0f, 0f);

        /// <summary>Point du monde de cette hauteur affiché à cette position.</summary>
        public static Vector3 ToWorld(MapPosition position, float height = 0f) =>
            new Vector3(position.X, height, position.Row - height);

        /// <summary>Position de la carte à laquelle un point du monde s'affiche, quelle que soit sa hauteur.</summary>
        public static MapPosition ToMap(Vector3 world) => new MapPosition(world.x, world.y + world.z);

        /// <summary>Position de la caméra pour que <paramref name="focus"/> soit au centre de l'image.</summary>
        public static Vector3 CameraPosition(MapPosition focus) =>
            ToWorld(focus) - (CameraRotation * Vector3.forward * CameraDistance);

        /// <summary>
        /// Règle la caméra pour qu'une unité sur X, Y ou Z fasse <see cref="MapPosition.PixelsPerTile"/> pixels
        /// dans une image de cette taille. L'inclinaison raccourcit Y et Z de √2 : la taille et l'aspect compensent.
        /// </summary>
        public static void Configure(Camera camera, int imageWidth, int imageHeight)
        {
            camera.orthographic = true;
            camera.orthographicSize = imageHeight / (2f * MapPosition.PixelsPerTile * Sqrt2);
            camera.aspect = (float)imageWidth / imageHeight * Sqrt2;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = CameraFarPlane;
            camera.transform.rotation = CameraRotation;
        }
    }
}
