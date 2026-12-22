using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.Diagnostics.Performance;
using Unity.Profiling;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Relève les compteurs natifs de l'image précédente, sans allouer. Un compteur absent de la plateforme laisse sa
    /// série vide.
    /// </summary>
    internal sealed class FrameProbe : IDisposable
    {
        private readonly Dictionary<string, SampleSeries> _series = new Dictionary<string, SampleSeries>();
        private readonly List<(SampleSeries Series, int Count)> _marks = new List<(SampleSeries Series, int Count)>();
        private readonly List<double[]> _remembered = new List<double[]>();
        private readonly List<Counter> _counters = new List<Counter>();
        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private readonly SampleSeries _cpu;
        private readonly SampleSeries _gpu;
        private ulong _lastFrameStart;

        public FrameProbe(int frames)
        {
            _cpu = AddSeries(PerformanceMetrics.CpuTime, frames);
            _gpu = AddSeries(PerformanceMetrics.GpuTime, frames);
            AddCounter(PerformanceMetrics.DrawCalls, ProfilerCategory.Render, "Draw Calls Count", frames);
            AddCounter(PerformanceMetrics.SetPassCalls, ProfilerCategory.Render, "SetPass Calls Count", frames);
            AddCounter(PerformanceMetrics.Triangles, ProfilerCategory.Render, "Triangles Count", frames);
            AddCounter(PerformanceMetrics.UsedMemory, ProfilerCategory.Memory, "Total Used Memory", frames);
            AddCounter(PerformanceMetrics.ManagedMemory, ProfilerCategory.Memory, "GC Used Memory", frames);
            AddCounter(PerformanceMetrics.AllocatedTotal, ProfilerCategory.Memory, "GC Allocated In Frame", frames);
        }

        public Dictionary<string, SampleSeries> Series => _series;

        /// <summary>Retient où en sont les mesures, pour pouvoir jeter les suivantes.</summary>
        public void Mark()
        {
            _marks.Clear();
            foreach (SampleSeries series in _series.Values)
            {
                _marks.Add((series, series.Count));
            }
        }

        /// <summary>Met de côté une copie des mesures relevées depuis <see cref="Mark"/>.</summary>
        public void Remember()
        {
            _remembered.Clear();
            foreach ((SampleSeries series, int count) in _marks)
            {
                _remembered.Add(series.CopyFrom(count));
            }
        }

        /// <summary>Remet les mesures mises de côté, après <see cref="Rewind"/>.</summary>
        public void Restore()
        {
            for (int i = 0; i < _marks.Count; i++)
            {
                foreach (double value in _remembered[i])
                {
                    _marks[i].Series.Add(value);
                }
            }
        }

        /// <summary>Jette les mesures relevées depuis <see cref="Mark"/>.</summary>
        public void Rewind()
        {
            foreach ((SampleSeries series, int count) in _marks)
            {
                series.RewindTo(count);
            }
        }

        public void Sample()
        {
            for (int i = 0; i < _counters.Count; i++)
            {
                Counter counter = _counters[i];
                if (counter.Recorder.Valid)
                {
                    counter.Series.Add(counter.Recorder.LastValue);
                }
            }

            SampleTimings();
        }

        public void Dispose()
        {
            foreach (Counter counter in _counters)
            {
                counter.Recorder.Dispose();
            }
        }

        private void SampleTimings()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) == 0)
            {
                return;
            }

            FrameTiming timing = _timings[0];
            if (timing.frameStartTimestamp == _lastFrameStart)
            {
                return;
            }

            _lastFrameStart = timing.frameStartTimestamp;
            AddTime(_cpu, Math.Max(timing.cpuMainThreadFrameTime, timing.cpuRenderThreadFrameTime));
            AddTime(_gpu, timing.gpuFrameTime);
        }

        /// <summary>Zéro signifie « non mesuré » pour FrameTimingManager.</summary>
        private static void AddTime(SampleSeries series, double milliseconds)
        {
            if (milliseconds > 0d)
            {
                series.Add(milliseconds);
            }
        }

        private void AddCounter(string metric, ProfilerCategory category, string counterName, int frames) =>
            _counters.Add(new Counter(ProfilerRecorder.StartNew(category, counterName), AddSeries(metric, frames)));

        private SampleSeries AddSeries(string metric, int frames)
        {
            var series = new SampleSeries(frames);
            _series.Add(metric, series);
            return series;
        }

        private readonly struct Counter
        {
            public Counter(ProfilerRecorder recorder, SampleSeries series)
            {
                Recorder = recorder;
                Series = series;
            }

            public readonly ProfilerRecorder Recorder;
            public readonly SampleSeries Series;
        }
    }
}
