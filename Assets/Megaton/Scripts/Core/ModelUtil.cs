using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 외부 모델의 실제 크기 측정. Quaternius 캐릭터는 뼈대 스케일이 100이라
    /// SkinnedMeshRenderer.bounds 와 BakeMesh 결과를 믿을 수 없다.
    /// 그래서 캐릭터는 실제 월드 위치가 정확한 '뼈(bone)' 위치로 경계를 잰다.
    /// </summary>
    public static class ModelUtil
    {
        public static Bounds TrueBounds(GameObject go)
        {
            bool has = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            void Add(Vector3 p) { if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p); }

            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer smr)
                {
                    if (smr.bones == null) continue;
                    foreach (var bone in smr.bones) if (bone) Add(bone.position);
                }
                else if (r is MeshRenderer)
                {
                    Add(r.bounds.min);
                    Add(r.bounds.max);
                }
            }
            if (!has) return new Bounds(go.transform.position, Vector3.one);

            // 뼈는 몸 안쪽에 있으므로 머리 위/발 아래/몸 두께만큼 여유를 더한다
            if (go.GetComponentInChildren<SkinnedMeshRenderer>() && !go.GetComponentInChildren<MeshRenderer>())
            {
                float h = b.size.y;
                b.Expand(new Vector3(h * 0.25f, h * 0.25f, h * 0.25f));
            }
            return b;
        }
    }
}
