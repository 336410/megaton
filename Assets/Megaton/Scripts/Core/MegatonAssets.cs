using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 외부 CC0 에셋(Quaternius) 목록. 에디터 빌더가 Resources/MegatonAssets.asset 으로 채운다.
    /// 없으면 게임은 기존 프리미티브 외형으로 동작한다.
    /// </summary>
    public class MegatonAssets : ScriptableObject
    {
        [Header("몬스터 (Quaternius Ultimate Monsters, CC0)")]
        public GameObject grunt;      // Orc
        public GameObject archer;     // Tribal
        public GameObject charger;    // Dino
        public GameObject wisp;       // Ghost
        public GameObject miniBoss;   // Yeti
        public GameObject finalBoss;  // Demon

        [Header("자연물 (Quaternius Ultimate Nature Pack, CC0)")]
        public GameObject[] forestTrees;
        public GameObject[] forestSmall;
        public GameObject[] snowTrees;
        public GameObject[] snowSmall;
        public GameObject[] volcanoTrees;
        public GameObject[] volcanoRocks;

        [Header("로비 (Quaternius Ultimate Animated Character Pack / Medieval Village Pack, CC0)")]
        public GameObject lobbyNpc;            // Worker_Male (주민)
        public GameObject[] villageBuildings;  // 여관, 대장간, 종탑, 풍차, 집 등
        public GameObject bonfire, well;
        public GameObject[] marketStands;
        public GameObject[] villageProps;      // 벤치, 통, 상자, 수레, 건초
        public GameObject fence;
        public GameObject[] villageRocks;

        static MegatonAssets inst;
        static bool loaded;

        public static MegatonAssets I
        {
            get
            {
                if (!loaded) { inst = Resources.Load<MegatonAssets>("MegatonAssets"); loaded = true; }
                return inst;
            }
        }

        public GameObject MonsterFor(EnemyKind kind, bool final)
        {
            switch (kind)
            {
                case EnemyKind.Grunt: return grunt;
                case EnemyKind.Archer: return archer;
                case EnemyKind.Charger: return charger;
                case EnemyKind.Wisp: return wisp;
                default: return final ? finalBoss : miniBoss;
            }
        }
    }
}
