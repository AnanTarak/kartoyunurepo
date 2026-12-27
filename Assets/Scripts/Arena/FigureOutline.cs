using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PatatesJoe.Arena
{
    /// <summary>Coloured line around a whole figure, whatever its model. Built from copies of its renderers.</summary>
    public sealed class FigureOutline : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int Width = Shader.PropertyToID("_Width");

        readonly List<GameObject> _parts = new List<GameObject>();
        readonly List<Renderer> _lines = new List<Renderer>();
        MaterialPropertyBlock _block;

        public bool Visible { get; private set; }

        public void Build(Transform model, Material mask, Material outline)
        {
            _block = new MaterialPropertyBlock();
            foreach (var source in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (source.sharedMesh == null || source.GetComponent<MeshRenderer>() == null) continue;
                Copy(source, mask);
                _lines.Add(Copy(source, outline));
            }
            Show(Highlight.None);
        }

        Renderer Copy(MeshFilter source, Material material)
        {
            var part = new GameObject(material.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(source.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(material, source.sharedMesh.subMeshCount).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _parts.Add(part);
            return renderer;
        }

        public void Show(Highlight highlight)
        {
            float width = HighlightStyle.OutlineOf(highlight);
            Visible = width > 0;
            foreach (var part in _parts) part.SetActive(Visible);
            if (!Visible) return;
            _block.SetColor(ColorId, HighlightStyle.ColorOf(highlight));
            _block.SetFloat(Width, width);
            foreach (var line in _lines) line.SetPropertyBlock(_block);
        }
    }
}
