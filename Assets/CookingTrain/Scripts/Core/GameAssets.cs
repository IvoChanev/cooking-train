using System;
using UnityEngine;

namespace CookingTrain
{
    [Serializable] public class SceneryProp { public GameObject prefab; public float minX = 10, maxX = 60, weight = 1, minScale = .9f, maxScale = 1.2f; [Tooltip("0 grows in open country, 1 only near towns")] public float town; public bool faceTrack; }

    /// <summary>Everything the game spawns or plays. Filled in by the Cooking Train > Rebuild menu command.</summary>
    public class GameAssets : ScriptableObject
    {
        static GameAssets i;
        public static GameAssets I => i != null ? i : i = Resources.Load<GameAssets>("GameAssets");

        public GameObject playerPrefab, worldItemPrefab;
        public GameObject[] enemyPrefabs, itemModels, weaponModels, villagers, groundChunks, playerModels, handModels, sliceModels;
        public GameObject doughModel, shellModel, speedBoard;
        public SceneryProp[] scenery;
        public Texture2D[] skylines, itemIcons;
        public AudioClip[] sfx, loops;
        public Font deviceFont, printFont;
        public Material skyMaterial, backdropMaterial, particleAlpha, particleAdd, retroUi, particleFlash, particleHalo, particleSnow, particlePuff, particleHaze, particleFire, worldText;
        /// <summary>Painted pieces of the interface, by name.</summary>
        public Sprite[] ui;
        public Sprite Ui(string name) { foreach (var s in ui) if (s != null && s.name == name) return s; Debug.LogError("No interface picture " + name); return null; }

        public GameObject MakeItem(ItemId id, Transform parent)
        {
            var go = Instantiate(itemModels[(int)id], parent);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            return go;
        }
    }
}
