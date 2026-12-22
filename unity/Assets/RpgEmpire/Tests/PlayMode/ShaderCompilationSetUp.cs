#if UNITY_EDITOR
using NUnit.Framework;
using UnityEditor;

namespace RpgEmpire.Tests
{
    /// <summary>
    /// Coupe la compilation différée des shaders pendant toute la suite : sinon le premier rendu d'une variante
    /// jamais compilée sort avec un autre shader.
    /// </summary>
    [SetUpFixture]
    public sealed class ShaderCompilationSetUp
    {
        private bool _asyncCompilation;

        [OneTimeSetUp]
        public void WaitForShaders()
        {
            _asyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
        }

        [OneTimeTearDown]
        public void Restore() => ShaderUtil.allowAsyncCompilation = _asyncCompilation;
    }
}
#endif
