using System;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>Lecture d'un clip dans le temps. Sans dépendance à Unity ni allocation par frame.</summary>
    public sealed class SpriteAnimator
    {
        private readonly SpriteClipSet _clips;

        public SpriteAnimator(SpriteClipSet clips, string clipId, SpriteDirection direction = SpriteDirection.Down)
        {
            _clips = clips ?? throw new ArgumentNullException(nameof(clips));
            ClipIndex = clips.IndexOf(clipId);
            Direction = direction;
        }

        public int ClipIndex { get; private set; }

        public SpriteClip Clip => _clips[ClipIndex];

        public SpriteDirection Direction { get; private set; }

        /// <summary>Temps écoulé dans le clip, ramené à sa durée.</summary>
        public double Elapsed { get; private set; }

        public int FrameIndex { get; private set; }

        public SpriteCell Cell => Clip.CellAt(Direction, FrameIndex);

        /// <summary>Vrai quand un clip non bouclé est arrivé au bout.</summary>
        public bool IsFinished => !Clip.Loop && Elapsed >= Clip.Duration;

        /// <summary>
        /// Demande un clip et une orientation ; à appeler à chaque frame sans précaution. Le temps
        /// repart à zéro si le clip change, ou si le personnage se tourne et que ses clips le veulent.
        /// </summary>
        /// <param name="restart">Relance le clip même s'il est déjà en cours (coups enchaînés).</param>
        /// <returns>Vrai si l'image affichée a pu changer.</returns>
        public bool Play(string clipId, SpriteDirection direction, bool restart = false)
        {
            int index = _clips.IndexOf(clipId);
            bool clipChanged = index != ClipIndex;
            bool turned = direction != Direction;
            if (!clipChanged && !turned && !restart)
            {
                return false;
            }

            ClipIndex = index;
            Direction = direction;
            if (clipChanged || restart || _clips.RestartOnTurn)
            {
                Elapsed = 0;
                FrameIndex = 0;
            }

            return true;
        }

        /// <summary>Avance le temps.</summary>
        /// <returns>Vrai si la frame a changé.</returns>
        public bool Tick(float deltaSeconds)
        {
            if (!(deltaSeconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            }

            Elapsed = Clip.Normalize(Elapsed + deltaSeconds);
            int frame = Clip.FrameIndexAt(Elapsed);
            if (frame == FrameIndex)
            {
                return false;
            }

            FrameIndex = frame;
            return true;
        }
    }
}
