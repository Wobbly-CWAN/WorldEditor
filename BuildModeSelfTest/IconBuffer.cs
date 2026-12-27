// The plan's fallback for icons: the same parts, box and view drawn by a CommandBuffer, without a camera or a copy.
// Kept in the self-test until it's needed.
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using MapOverlay;
using BuildModeMod;

namespace BuildModeSelfTest
{
    internal static class IconBuffer
    {
        internal static byte[] Draw(IconParts parts)
        {
            const int size = IconCamera.Size;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var was = RenderTexture.active;
            try
            {
                var black = Once(parts, rt, picture, Color.black);
                var white = Once(parts, rt, picture, Color.white);
                return IconMath.Cut(black, white);
            }
            finally
            {
                RenderTexture.active = was;
                Object.Destroy(picture);
                rt.Release();
                Object.Destroy(rt);
            }
        }

        private static byte[] Once(IconParts parts, RenderTexture rt, Texture2D picture, Color background)
        {
            var turn = parts.Turn;
            var pos = parts.Box.center - turn * Vector3.forward * parts.Distance;
            float half = parts.Half;
            var cmd = new CommandBuffer { name = "runa icon" };
            try
            {
                cmd.SetRenderTarget(rt);
                cmd.ClearRenderTarget(true, true, background);
                cmd.SetViewProjectionMatrices(Matrix4x4.TRS(pos, turn, new Vector3(1f, 1f, -1f)).inverse,
                    Matrix4x4.Ortho(-half, half, -half, half, 0.01f, parts.Far));
                cmd.SetGlobalVector("_WorldSpaceCameraPos", pos);
                var light = Quaternion.Euler(45f, 10f, 0f) * Vector3.forward;
                cmd.SetGlobalVector("_WorldSpaceLightPos0", new Vector4(-light.x, -light.y, -light.z, 0f));
                cmd.SetGlobalVector("_LightColor0", new Vector4(0.9f, 0.9f, 0.9f, 1f));
                cmd.EnableShaderKeyword("DIRECTIONAL");
                cmd.EnableShaderKeyword("LIGHTPROBE_SH");
                foreach (var off in new[] { "SHADOWS_SCREEN", "FOG_LINEAR", "FOG_EXP", "FOG_EXP2", "VERTEXLIGHT_ON", "LIGHTMAP_ON" })
                    cmd.DisableShaderKeyword(off);
                var block = new MaterialPropertyBlock();
                foreach (var name in new[] { "unity_SHAr", "unity_SHAg", "unity_SHAb" }) block.SetVector(name, new Vector4(0f, 0f, 0f, 0.55f));
                foreach (var name in new[] { "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" }) block.SetVector(name, Vector4.zero);
                block.SetTexture("unity_SpecCube0", ReflectionProbe.defaultTexture);
                block.SetVector("unity_SpecCube0_HDR", new Vector4(1f, 1f, 0f, 0f));
                var draws = parts.List.SelectMany(part => Enumerable.Range(0, part.Mesh.subMeshCount)
                        .Select(sub => new { part, sub, material = part.Materials[Mathf.Min(sub, part.Materials.Length - 1)] }))
                    .Where(d => d.material != null).OrderBy(d => d.material.renderQueue);
                foreach (var d in draws)
                {
                    int pass = d.material.FindPass("FORWARD");
                    cmd.DrawMesh(d.part.Mesh, d.part.Matrix, d.material, d.sub, pass < 0 ? 0 : pass, block);
                }
                cmd.DisableShaderKeyword("DIRECTIONAL");
                cmd.DisableShaderKeyword("LIGHTPROBE_SH");
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = rt;
                picture.ReadPixels(new Rect(0, 0, IconCamera.Size, IconCamera.Size), 0, 0);
                var got = picture.GetPixels32();
                var bytes = new byte[got.Length * 4];
                for (int i = 0; i < got.Length; i++)
                {
                    bytes[i * 4] = got[i].r; bytes[i * 4 + 1] = got[i].g; bytes[i * 4 + 2] = got[i].b; bytes[i * 4 + 3] = got[i].a;
                }
                return bytes;
            }
            finally { cmd.Release(); }
        }
    }
}
