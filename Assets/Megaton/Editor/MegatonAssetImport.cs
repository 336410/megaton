using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Megaton.EditorTools
{
    /// <summary>
    /// Quaternius FBX 가져오기 설정.
    /// 몬스터: 레거시 애니메이션(Animation 컴포넌트, 컨트롤러 불필요). 자연물: 애니메이션/리그 없음.
    /// </summary>
    class MegatonModelImporter : AssetPostprocessor
    {
        const string Monsters = "Assets/ThirdParty/Quaternius_UltimateMonsters";
        const string Nature = "Assets/ThirdParty/Quaternius_UltimateNature";
        const string Characters = "Assets/ThirdParty/Quaternius_Characters";
        const string Village = "Assets/ThirdParty/Quaternius_MedievalVillage";

        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            if (assetPath.StartsWith(Monsters) || assetPath.StartsWith(Characters))
            {
                mi.animationType = ModelImporterAnimationType.Legacy;
                mi.importAnimation = true;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
            else if (assetPath.StartsWith(Nature) || assetPath.StartsWith(Village))
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            }
        }
    }

    public static class MegatonAssetRegistry
    {
        const string RegistryPath = "Assets/Megaton/Resources/MegatonAssets.asset";
        const string Monsters = "Assets/ThirdParty/Quaternius_UltimateMonsters/";
        const string Nature = "Assets/ThirdParty/Quaternius_UltimateNature";
        const string Characters = "Assets/ThirdParty/Quaternius_Characters/";
        const string Village = "Assets/ThirdParty/Quaternius_MedievalVillage";

        static GameObject[] VillageMatching(string regex)
        {
            if (!Directory.Exists(Village)) return new GameObject[0];
            var re = new System.Text.RegularExpressions.Regex(regex);
            return Directory.GetFiles(Village, "*.fbx")
                .Select(p => p.Replace('\\', '/'))
                .Where(p => re.IsMatch(Path.GetFileNameWithoutExtension(p)))
                .OrderBy(p => p)
                .Select(Model).Where(g => g).ToArray();
        }

        static GameObject Model(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        static GameObject[] NatureMatching(string regex)
        {
            if (!Directory.Exists(Nature)) return new GameObject[0];
            var re = new System.Text.RegularExpressions.Regex(regex);
            return Directory.GetFiles(Nature, "*.fbx")
                .Select(p => p.Replace('\\', '/'))
                .Where(p => re.IsMatch(Path.GetFileNameWithoutExtension(p)))
                .OrderBy(p => p)
                .Select(Model).Where(g => g).ToArray();
        }

        /// <summary>Resources/MegatonAssets.asset 을 만들고 모델을 연결한다.</summary>
        public static void Build()
        {
            var reg = AssetDatabase.LoadAssetAtPath<MegatonAssets>(RegistryPath);
            if (!reg)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RegistryPath));
                reg = ScriptableObject.CreateInstance<MegatonAssets>();
                AssetDatabase.CreateAsset(reg, RegistryPath);
            }
            reg.grunt = Model(Monsters + "Orc.fbx");
            reg.archer = Model(Monsters + "Tribal.fbx");
            reg.charger = Model(Monsters + "Dino.fbx");
            reg.wisp = Model(Monsters + "Ghost.fbx");
            reg.miniBoss = Model(Monsters + "Yeti.fbx");
            reg.finalBoss = Model(Monsters + "Demon.fbx");

            reg.forestTrees = NatureMatching(@"^(CommonTree_\d|PineTree_\d|BirchTree_\d)$");
            reg.forestSmall = NatureMatching(@"^(Bush_\d|Rock_Moss_\d|TreeStump_Moss|WoodLog_Moss|Grass|Flowers|Plant_\d)$");
            reg.snowTrees = NatureMatching(@"^(PineTree_Snow_\d|CommonTree_Snow_\d|BirchTree_Dead_Snow_\d)$");
            reg.snowSmall = NatureMatching(@"^(Rock_Snow_\d|Bush_Snow_\d|TreeStump_Snow|WoodLog_Snow)$");
            reg.volcanoTrees = NatureMatching(@"^(CommonTree_Dead_\d|Willow_Dead_\d)$");
            reg.volcanoRocks = NatureMatching(@"^Rock_\d$");

            // 로비: 주민 NPC + 중세 마을 (파일이 없으면 비워 두고 로비는 평지로 동작)
            reg.lobbyNpc = Model(Characters + "Worker_Male.fbx");
            reg.villageBuildings = VillageMatching(@"^(Bell_Tower|Blacksmith|House_\d|Inn|Mill|Sawmill|Stable)$");
            var bon = VillageMatching(@"^Bonfire_Lit$"); reg.bonfire = bon.Length > 0 ? bon[0] : null;
            var well = VillageMatching(@"^Well$"); reg.well = well.Length > 0 ? well[0] : null;
            reg.marketStands = VillageMatching(@"^MarketStand_\d$");
            reg.villageProps = VillageMatching(@"^(Bench_1|Barrel|Crate|Cart|Hay)$");
            var fence = VillageMatching(@"^Fence$"); reg.fence = fence.Length > 0 ? fence[0] : null;
            reg.villageRocks = VillageMatching(@"^Rock_\d$");
            Debug.Log($"[Megaton] 로비 에셋: NPC {(reg.lobbyNpc ? "있음" : "없음")}, 건물 {reg.villageBuildings.Length}, 장터 {reg.marketStands.Length}, 소품 {reg.villageProps.Length}");
            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Megaton] 에셋 등록: 몬스터 {(reg.grunt ? 6 : 0)}종, 숲 {reg.forestTrees.Length}+{reg.forestSmall.Length}, 설원 {reg.snowTrees.Length}+{reg.snowSmall.Length}, 화산 {reg.volcanoTrees.Length}+{reg.volcanoRocks.Length}");
        }
    }
}
