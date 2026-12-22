using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;

namespace RpgEmpire.Editor.Diagnostics
{
    /// <summary>Retire des versions finales le shader du mode debug, que la scène de démarrage y inclurait.</summary>
    internal sealed class DebugShaderStripper : IPreprocessBuildWithReport, IPreprocessShaders
    {
        private const string DebugShader = "Hidden/RpgEmpire/DebugLines";

        // Statique : Unity crée une instance par interface.
        private static bool _isFinalBuild;

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) =>
            _isFinalBuild = (report.summary.options & BuildOptions.Development) == 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (_isFinalBuild && shader.name == DebugShader)
            {
                data.Clear();
            }
        }
    }
}
