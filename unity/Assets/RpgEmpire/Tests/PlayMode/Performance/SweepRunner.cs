using System;
using RpgEmpire.Domain.Common;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Exécute une étape par image. En premier dans LateUpdate : la partie a déjà placé la caméra sur le joueur, et
    /// les lampes la lisent ensuite. Les compteurs relevés sont ceux de l'image précédente, entière.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    internal sealed class SweepRunner : MonoBehaviour
    {
        private Action<double>? _move;
        private FrameProbe? _probe;
        private MachineLoadMeter? _others;
        private int _frames;
        private int _end;
        private int _frame;
        private int _settle;

        public bool IsDone => _settle == 0 && _frame >= _end;

        /// <summary>Joue une partie du trajet.</summary>
        /// <param name="frames">Nombre d'images du trajet entier.</param>
        /// <param name="first">Première image à jouer.</param>
        /// <param name="count">Nombre d'images à jouer.</param>
        /// <param name="settle">Images jouées d'abord sur place, sans mesure.</param>
        /// <param name="move">Reçoit la part du trajet, de 0 à 1.</param>
        public void Begin(
            int frames,
            int first,
            int count,
            int settle,
            Action<double>? move,
            FrameProbe? probe,
            MachineLoadMeter? others)
        {
            _frames = frames;
            _frame = first;
            _end = first + count;
            _settle = settle;
            _move = move;
            _probe = probe;
            _others = others;
        }

        private void LateUpdate()
        {
            if (IsDone)
            {
                return;
            }

            _move?.Invoke(_frames > 1 ? _frame / (_frames - 1d) : 0d);
            _others?.Tick();
            if (_settle > 0)
            {
                _settle--;
                return;
            }

            _probe?.Sample();
            _frame++;
        }
    }
}
