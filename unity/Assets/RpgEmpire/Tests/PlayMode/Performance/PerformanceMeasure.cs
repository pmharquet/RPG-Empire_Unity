using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Diagnostics.Performance;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Mesure un scénario et le compare au budget, voir docs/performances.md. Libère la cadence d'affichage à sa
    /// création et la rend dans <see cref="Dispose"/> : à créer dans SetUp et à libérer dans TearDown, car un test
    /// qui échoue abandonne sa coroutine en route.
    /// </summary>
    internal sealed class PerformanceMeasure : IDisposable
    {
        public const string DefaultReport = "performance";

        public const float ViewWidth = (float)WorldCamera.ImageWidth / MapPosition.PixelsPerTile;
        public const float ViewHeight = (float)WorldCamera.ImageHeight / MapPosition.PixelsPerTile;

        /// <summary>Limite d'un test, chargement compris : il a déjà pris plus de quatre minutes.</summary>
        public const int TestMilliseconds = 20 * 60 * 1000;

        /// <summary>Limite de la mesure seule, comptée une fois la partie commencée.</summary>
        private const float MeasureSeconds = 600f;

        /// <summary>
        /// Temps pendant lequel un bloc gêné peut être refait. Ensuite, chaque bloc est gardé tel quel : le reste de
        /// <see cref="MeasureSeconds"/> suffit à finir.
        /// </summary>
        private const float RetrySeconds = 300f;

        private const string BudgetVariable = "RPG_PERF_BUDGET";
        private const string ReportVariable = "RPG_PERF_REPORT";

        /// <summary>Deux triangles par tuile visible : en dessous, le sol n'est pas à l'écran.</summary>
        private const double FloorTriangles = 2d * ViewWidth * ViewHeight;

        /// <summary>
        /// Images jouées sans mesure avant chaque bloc : la lecture de la charge ralentit la première et y alloue, et
        /// les temps d'image arrivent avec quelques images de retard.
        /// </summary>
        private const int SettleFrames = 15;

        /// <summary>Images jouées sans mesure avant de refaire un bloc, le temps que le pic passe.</summary>
        private const int RetryFrames = 500;

        private const int ControlFrames = 60;
        private const int ControlBytes = 64 * 1024;

        private readonly int _vSyncCount = QualitySettings.vSyncCount;
        private readonly int _targetFrameRate = Application.targetFrameRate;
        private readonly bool _runInBackground = Application.runInBackground;
        private readonly float _volume = AudioListener.volume;
        private SweepRunner? _runner;
        private float _limit = float.PositiveInfinity;

        public PerformanceMeasure()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;

            // Muet dans les haut-parleurs, mais mixé comme en jeu : son coût reste mesuré.
            AudioListener.volume = 0f;
        }

        public void Dispose()
        {
            QualitySettings.vSyncCount = _vSyncCount;
            Application.targetFrameRate = _targetFrameRate;
            Application.runInBackground = _runInBackground;
            AudioListener.volume = _volume;
            if (_runner != null)
            {
                Object.Destroy(_runner.gameObject);
            }
        }

        /// <summary>
        /// Charge le scénario, le parcourt une première fois sans mesurer, puis mesure et juge. Un bloc d'images pris
        /// pendant que d'autres programmes chargent la machine est refait, un nombre limité de fois.
        /// </summary>
        /// <param name="move">
        /// Appelé à chaque image avec la part du trajet, de 0 à 1, comptée en images. Elle repart de 0 au début de
        /// chaque passage, s'arrête entre deux blocs et revient au début d'un bloc refait. Un trajet en temps réel peut
        /// l'ignorer et lire l'horloge.
        /// </param>
        /// <param name="reportName">Nom du rapport, sans extension : un par mesure.</param>
        /// <param name="describe">Ajoute au rapport, une fois la mesure finie, ce que le scénario a montré.</param>
        public IEnumerator Run(
            IPerformanceScenario scenario,
            Action<double> move,
            string reportName = DefaultReport,
            Action<IDictionary<string, string>>? describe = null)
        {
            PerformanceBudget budget = LoadBudget();
            yield return CloseGame();
            var host = new GameObject("Performance Sweep");
            Object.DontDestroyOnLoad(host);
            _runner = host.AddComponent<SweepRunner>();

            // Avant le jeu : ce que l'éditeur et le cadre de test allouent à eux seuls.
            double environmentAllocations = 0d;
            using (var probe = new FrameProbe(budget.BaselineFrames))
            {
                yield return DriveAll(budget.BaselineFrames, null, probe);

                SampleSeries allocated = probe.Series[PerformanceMetrics.AllocatedTotal];
                if (allocated.Count > 0)
                {
                    environmentAllocations = allocated.Summarize().Median;
                }
            }

            // Un compteur muet rendrait zéro octet quoi que fasse le jeu : il doit voir une allocation voulue.
            double controlAllocations = 0d;
            using (var probe = new FrameProbe(ControlFrames))
            {
                yield return DriveAll(ControlFrames, _ => GC.KeepAlive(new byte[ControlBytes]), probe);
                SampleSeries allocated = probe.Series[PerformanceMetrics.AllocatedTotal];
                if (allocated.Count > 0)
                {
                    controlAllocations = allocated.Summarize().Median - environmentAllocations;
                }
            }

            yield return scenario.Load();
            _limit = Time.realtimeSinceStartup + MeasureSeconds;

            // Premier passage : chargements, compilation des shaders et remplissage des réserves.
            yield return DriveAll(budget.WarmupFrames, move, null);

            GC.Collect();
            yield return null;

            PerformanceReport report;
            var plan = new BlockPlan(budget.MeasuredFrames);
            using (var probe = new FrameProbe(budget.MeasuredFrames))
            using (var others = new MachineLoadMeter())
            {
                yield return MeasureBlocks(plan, budget.MeasuredFrames, move, probe, others);

                Dictionary<string, SampleSeries> series = probe.Series;
                if (controlAllocations >= ControlBytes)
                {
                    series[PerformanceMetrics.Allocated] =
                        series[PerformanceMetrics.AllocatedTotal].Above(environmentAllocations);
                }

                Dictionary<string, string> environment = DescribeEnvironment();
                environment["allocationControl"] = $"{controlAllocations:0} octets vus sur {ControlBytes}";
                environment["freeMemory"] = $"{MachineLoadMeter.FreeMemoryMegabytes} Mo à la fin";
                describe?.Invoke(environment);
                report = PerformanceReport.Create(budget, series, environment, plan);
            }

            string file = ReportPath(reportName);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, report.ToJson());
            string verdict = report.Passed ? "OK" : report.IsInconclusive ? "NON CONCLUANT" : "ECHEC";
            string load = report.IsDisturbed ? "perturbé par d'autres programmes" : "sans perturbation";
            Debug.Log($"[performance] {verdict}, {load}, rapport : {file}");

            Assert.That(
                report.Metrics.TryGetValue(PerformanceMetrics.Triangles, out SampleSummary triangles)
                    && triangles.Median >= FloorTriangles,
                Is.True,
                "la carte n'est pas affichée : la mesure ne prouve rien");
            string cause = report.IsInconclusive ? "machine occupée par d'autres programmes, " : string.Empty;
            Assert.That(report.Passed, Is.True, $"{cause}budget dépassé, voir {file}\n{report.DescribeFailures()}");
        }

        /// <summary>
        /// Ferme la partie de la mesure précédente : elle compterait dans ce que l'environnement alloue à lui seul.
        /// </summary>
        private static IEnumerator CloseGame()
        {
            Scene empty = SceneManager.CreateScene($"Mesure {Time.frameCount}");
            foreach (GameBootstrap game in Object.FindObjectsByType<GameBootstrap>(FindObjectsSortMode.None))
            {
                Scene scene = game.gameObject.scene;
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        private IEnumerator MeasureBlocks(
            BlockPlan plan, int frames, Action<double> move, FrameProbe probe, MachineLoadMeter others)
        {
            float retryLimit = Time.realtimeSinceStartup + RetrySeconds;
            while (!plan.IsDone)
            {
                probe.Mark();
                others.Begin();
                yield return Drive(frames, plan.First, plan.Count, SettleFrames, move, probe, others);
                bool isSettled = plan.Judge(others.End(), Time.realtimeSinceStartup < retryLimit);
                if (plan.IsLastBest)
                {
                    probe.Remember();
                }

                probe.Rewind();
                if (isSettled)
                {
                    probe.Restore();
                }
                else
                {
                    yield return Drive(frames, plan.First, 0, RetryFrames, move, null, null);
                }
            }
        }

        private IEnumerator DriveAll(int frames, Action<double>? move, FrameProbe? probe) =>
            Drive(frames, 0, frames, 0, move, probe, null);

        /// <summary>Attend la fin d'un passage, sans allouer : ce serait compté avec le jeu.</summary>
        private IEnumerator Drive(
            int frames,
            int first,
            int count,
            int settle,
            Action<double>? move,
            FrameProbe? probe,
            MachineLoadMeter? others)
        {
            _runner!.Begin(frames, first, count, settle, move, probe, others);
            while (!_runner.IsDone)
            {
                if (Time.realtimeSinceStartup > _limit)
                {
                    Assert.Fail($"mesure inachevée {MeasureSeconds} s après le début de la partie");
                }

                yield return null;
            }
        }

        private static PerformanceBudget LoadBudget()
        {
            string? file = Environment.GetEnvironmentVariable(BudgetVariable);
            return string.IsNullOrEmpty(file) ? PerformanceBudget.Default : PerformanceBudget.Parse(File.ReadAllText(file));
        }

        /// <summary>La variable désigne le rapport par défaut ; les autres vont dans le même dossier.</summary>
        private static string ReportPath(string reportName)
        {
            string? file = Environment.GetEnvironmentVariable(ReportVariable);
            if (!string.IsNullOrEmpty(file) && reportName == DefaultReport)
            {
                return Path.GetFullPath(file);
            }

            string folder = !string.IsNullOrEmpty(file)
                ? Path.GetDirectoryName(Path.GetFullPath(file))!
                : Application.isEditor
                    ? Path.Combine(Application.dataPath, "..", "TestResults")
                    : Application.persistentDataPath;
            return Path.GetFullPath(Path.Combine(folder, reportName + ".json"));
        }

        /// <summary>Taille demandée pour une face d'ombre de lampe : elle pèse sur le temps GPU de la nuit.</summary>
        private static string DescribeLampShadows() =>
            GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset
                ? $"{asset.additionalLightsShadowResolutionTierHigh}, atlas {asset.additionalLightsShadowmapResolution}"
                : "inconnue";

        private static Dictionary<string, string> DescribeEnvironment() => new Dictionary<string, string>
        {
            ["unity"] = Application.unityVersion,
            ["platform"] = Application.platform.ToString(),
            ["cpu"] = SystemInfo.processorType,
            ["gpu"] = SystemInfo.graphicsDeviceName,
            ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(),
            ["screen"] = $"{Screen.width}x{Screen.height}",
            ["batchMode"] = Application.isBatchMode.ToString(),
            ["lampShadowSize"] = DescribeLampShadows(),
            ["frameTiming"] = FrameTimingManager.IsFeatureEnabled().ToString(),
        };
    }
}
