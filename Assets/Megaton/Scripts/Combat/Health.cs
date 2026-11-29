using System;
using UnityEngine;

namespace Megaton
{
    /// <summary>적의 체력. 플레이어 체력은 PlayerStats 가 관리한다.</summary>
    public class Health : MonoBehaviour
    {
        public float max = 50f;
        public float current = 50f;
        public bool Dead => current <= 0f;
        public event Action<float, bool, Vector3> OnDamaged; // amount, crit, point
        public event Action OnDeath;

        public void Init(float hp) { max = current = hp; }

        /// <summary>피해를 입히고 실제로 깎인 양을 반환.</summary>
        public float Damage(float amount, Vector3 point, bool crit = false)
        {
            if (Dead || amount <= 0f) return 0f;
            float d = Mathf.Min(current, amount);
            current -= d;
            OnDamaged?.Invoke(d, crit, point);
            if (current <= 0f) OnDeath?.Invoke();
            return d;
        }
    }
}
