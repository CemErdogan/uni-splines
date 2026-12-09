using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines.Tests
{
    public class MeshShaderTests
    {
        [Test]
        public void LineShadersCompileWithoutErrors([Values(SplineLine.ShaderName, SplineLine.OpaqueShaderName)] string name)
        {
            var shader = Shader.Find(name);
            Assert.That(shader, Is.Not.Null);
            var material = new Material(shader);
            for (var pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material, pass, true);
            Object.DestroyImmediate(material);
            var messages = ShaderUtil.GetShaderMessages(shader);
            for (var i = 0; i < messages.Length; i++)
            {
                if (messages[i].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Assert.Fail($"{messages[i].message} line {messages[i].line}");
            }
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
        }

        [Test]
        public void OpaqueLineShaderIsForwardOnlySoDeferredDrawsIt()
        {
            var data = ShaderUtil.GetShaderData(Shader.Find(SplineLine.OpaqueShaderName));
            Assert.That(data.SubshaderCount, Is.InRange(1, 2));
            Assert.That(data.GetSubshader(data.SubshaderCount - 1).GetPass(0).FindTagValue(new ShaderTagId("LightMode")).name, Is.EqualTo("Always").IgnoreCase);
            if (data.SubshaderCount == 1) Assert.Ignore("URP is not installed, so the shader has only its built-in sub-shader.");
            var universal = data.GetSubshader(0);
            var lightModes = new List<string>();
            for (var i = 0; i < universal.PassCount; i++) lightModes.Add(universal.GetPass(i).FindTagValue(new ShaderTagId("LightMode")).name);
            Assert.That(lightModes, Is.EquivalentTo(new[] { "UniversalForwardOnly", "DepthOnly", "DepthNormalsOnly" }));
        }

        [Test]
        public void LineShadersHaveABuiltInFallbackThatCompiles([Values(SplineLine.ShaderName, SplineLine.OpaqueShaderName)] string name)
        {
            var shader = Shader.Find(name);
            var data = ShaderUtil.GetShaderData(shader);
            Assert.That(data.SubshaderCount, Is.InRange(1, 2));
            var fallback = data.GetSubshader(data.SubshaderCount - 1);
            Assert.That(fallback.PassCount, Is.EqualTo(1));
            var pass = fallback.GetPass(0);
            for (var stage = 0; stage < 2; stage++)
            {
                var type = stage == 0 ? UnityEditor.Rendering.ShaderType.Vertex : UnityEditor.Rendering.ShaderType.Fragment;
                var info = pass.CompileVariant(type, new string[0], UnityEditor.Rendering.ShaderCompilerPlatform.Metal, BuildTarget.StandaloneOSX);
                for (var i = 0; i < info.Messages.Length; i++)
                {
                    if (info.Messages[i].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Assert.Fail($"{info.Messages[i].message} line {info.Messages[i].line}");
                }
                Assert.That(info.Success, Is.True);
            }
        }
    }
}
