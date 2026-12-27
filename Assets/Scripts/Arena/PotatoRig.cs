using PatatesJoe.Data;
using UnityEngine;

namespace PatatesJoe.Arena
{
    /// <summary>Sits on the shared Patates Joe prefab and dresses it as a specific card.</summary>
    public sealed class PotatoRig : MonoBehaviour
    {
        [SerializeField] Renderer body;
        [Tooltip("Optional. Receives the skin's Animator override.")]
        [SerializeField] Animator animator;

        public void ApplySkin(PotatoSkin skin)
        {
            if (skin.bodyMaterial != null) body.sharedMaterial = skin.bodyMaterial;
            if (skin.animatorOverride != null && animator != null)
                animator.runtimeAnimatorController = skin.animatorOverride;

            foreach (var accessory in skin.accessories)
            {
                if (accessory.prefab == null) continue;
                var bone = FindBone(transform, accessory.boneName);
                if (bone == null)
                {
                    Debug.LogWarning($"Bone '{accessory.boneName}' not found on {name}.", this);
                    continue;
                }
                Instantiate(accessory.prefab, bone, false);
            }
        }

        static Transform FindBone(Transform root, string boneName)
        {
            if (root.name == boneName) return root;
            foreach (Transform child in root)
            {
                var found = FindBone(child, boneName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
