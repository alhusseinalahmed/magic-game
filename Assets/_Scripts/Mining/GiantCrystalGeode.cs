using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Giant embedded 3D Crystal Geode nestled inside underground caves and Treasure Vaults.
    /// Watertight MeshFilter + Sliceable component so the player can either mine it with their
    /// Pickaxe OR slice it cleanly in half with Cleave [RMB] for a 2x-5x JACKPOT gem fountain!
    /// </summary>
    public class GiantCrystalGeode : MonoBehaviour
    {
        public OreType oreType = OreType.Amethyst;
        public float maxHp = 110f;
        public int baseGemYield = 6;
        public bool isCoreMegaGeode = false;

        private float currentHp;
        private bool isBroken;
        private Vector3 baseScale;
        private float hitShakeTimer;
        private Material runtimeMat;
        private Light geodeLight;

        public bool IsBroken => isBroken;

        public static GiantCrystalGeode Spawn(Vector3 worldPos, OreType type, float hp, int baseYield, float scale = 1.35f, bool megaCore = false)
        {
            OreDefinition def = MiningCatalog.GetOre(type);
            GameObject obj = new GameObject(megaCore ? "AncientCore_MegaGeode" : $"GiantGeode_{def.displayName}");
            obj.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            obj.transform.localScale = Vector3.one * scale;

            int sliceLayer = LayerMask.NameToLayer("Sliceable");
            obj.layer = sliceLayer >= 0 ? sliceLayer : 0;

            MeshFilter mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildWatertightGeodeMesh(megaCore ? 1.45f : 1.0f);

            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = def.baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", def.baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.94f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.25f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", def.baseColor * (megaCore ? 2.4f : 1.55f));
            }
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Watertight collider for both Pickaxe hits and Cleave raycasts
            BoxCollider bc = obj.AddComponent<BoxCollider>();
            bc.size = megaCore ? new Vector3(2.3f, 2.5f, 2.0f) : new Vector3(1.55f, 1.75f, 1.4f);

            Rigidbody rb = obj.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezePositionZ;

            Sliceable sliceable = obj.AddComponent<Sliceable>();
            sliceable.canBeSliced = true;
            sliceable.isEnemy = false;
            sliceable.burnAwayAfterSlice = true;
            sliceable.propBurnDelay = 1.6f;
            sliceable.burnDuration = 0.85f;
            sliceable.crossSectionMaterial = mat;

            // Warm magical beacon light so finding a Geode in a cave feels breathtaking!
            GameObject lightObj = new GameObject("GeodeGlowLight");
            lightObj.transform.SetParent(obj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.2f, -1.2f);
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = def.baseColor;
            l.intensity = megaCore ? 14f : 7.5f;
            l.range = megaCore ? 15f : 9.5f;
            l.shadows = LightShadows.None;

            GiantCrystalGeode geode = obj.AddComponent<GiantCrystalGeode>();
            geode.oreType = type;
            geode.maxHp = hp;
            geode.currentHp = hp;
            geode.baseGemYield = baseYield;
            geode.baseScale = obj.transform.localScale;
            geode.runtimeMat = mat;
            geode.geodeLight = l;
            geode.isCoreMegaGeode = megaCore;
            return geode;
        }

        private void OnDestroy()
        {
            if (runtimeMat != null)
                Destroy(runtimeMat);
        }

        private void Update()
        {
            if (isBroken) return;

            // Gentle crystalline breathing shimmer
            float pulse = 1f + 0.035f * Mathf.Sin(Time.time * 3.4f + transform.position.x);
            if (geodeLight != null)
                geodeLight.intensity = (isCoreMegaGeode ? 13f : 7.0f) * pulse;

            if (hitShakeTimer > 0f)
            {
                hitShakeTimer -= Time.deltaTime;
                float shake = Mathf.Sin(hitShakeTimer * 70f) * 0.08f;
                transform.localScale = baseScale * (1f + shake);
            }
            else
            {
                transform.localScale = baseScale * (0.985f + 0.015f * pulse);
            }
        }

        /// <summary>
        /// Called when struck by the player's Pickaxe (standard yield + chip drops).
        /// </summary>
        public bool ApplyPickaxeDamage(float damage, Vector3 hitPoint)
        {
            if (isBroken) return false;

            currentHp -= damage;
            hitShakeTimer = 0.14f;
            OreDefinition def = MiningCatalog.GetOre(oreType);

            AnimeBloodFX.SpawnCrystalShardBurst(hitPoint, Vector3.up, def.baseColor, Color.white, 0.9f);
            AnimeVFXLibrary.SpawnImpactFlare(hitPoint + Vector3.back * 0.3f, def.glowHDR, def.baseColor * 2f, 1.25f, 0.18f, false);

            // Drop a bonus chip occasionally while mining!
            if (Random.value < 0.32f)
            {
                Vector3 pop = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(4.5f, 7.2f), 0f);
                OrePickup.Spawn(oreType, hitPoint, pop);
            }

            if (currentHp <= 0f)
            {
                ShatterGeode(wasCleaved: false, Vector3.up);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Called by CleaveSpell when sliced cleanly in half — JACKPOT GEM FOUNTAIN!
        /// </summary>
        public void OnCleaved(Vector3 cutCenter, Vector3 slashDirection)
        {
            if (isBroken) return;
            ShatterGeode(wasCleaved: true, slashDirection);
        }

        private void ShatterGeode(bool wasCleaved, Vector3 slashDir)
        {
            isBroken = true;
            OreDefinition def = MiningCatalog.GetOre(oreType);

            float cleaveMult = 1f;
            if (wasCleaved)
            {
                cleaveMult = MiningProgressionManager.Instance != null
                    ? MiningProgressionManager.Instance.CleaveJackpotMultiplier
                    : 2.2f;
                if (MiningProgressionManager.Instance != null)
                    MiningProgressionManager.Instance.RecordGeodeCleaved();
            }

            int totalGems = Mathf.Clamp(Mathf.RoundToInt(baseGemYield * cleaveMult), 4, 24);
            float valueBoost = wasCleaved ? Mathf.Max(1f, (baseGemYield * cleaveMult) / totalGems) : 1f;

            Vector3 origin = transform.position;
            for (int i = 0; i < totalGems; i++)
            {
                float spreadX = Random.Range(-6.2f, 6.2f);
                float popY = Random.Range(5.2f, 11.8f);
                Vector3 jitter = new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.3f, 0.45f), 0f);
                OrePickup.Spawn(oreType, origin + jitter, new Vector3(spreadX, popY, 0f), valueBoost);
            }

            AnimeBloodFX.SpawnCrystalShardBurst(origin, slashDir, def.baseColor, new Color(1f, 0.94f, 0.65f), wasCleaved ? 1.85f : 1.25f);
            AnimeVFXLibrary.SpawnImpactFlare(origin + Vector3.back * 0.4f, def.glowHDR * 1.4f, def.baseColor * 3.5f, wasCleaved ? 3.8f : 2.3f, 0.34f, withDistortionRing: true);

            if (wasCleaved)
            {
                AnimeAudioManager.PlayGeodeJackpot();
                if (CombatArenaManager.Instance != null)
                {
                    string label = isCoreMegaGeode
                        ? $"ANCIENT CORE CLEAVED!! JACKPOT x{cleaveMult:0.0}!"
                        : $"GEODE CLEAVE JACKPOT x{cleaveMult:0.0}!";
                    CombatArenaManager.Instance.ShowBanner(label, def.baseColor, 1.9f);
                }
            }
            else
            {
                AnimeAudioManager.PlayBlockBreak(isOre: true);
                if (isCoreMegaGeode && CombatArenaManager.Instance != null)
                    CombatArenaManager.Instance.ShowBanner("ANCIENT CORE SHATTERED!!", new Color(1f, 0.86f, 0.32f), 2.1f);
                Destroy(gameObject);
            }
        }

        private static Mesh BuildWatertightGeodeMesh(float radiusScale)
        {
            // Clean watertight 12-faceted icosahedron-like crystal boulder for crisp MeshSlicer cuts!
            Mesh mesh = new Mesh { name = "GiantCrystalGeodeMesh" };
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;

            Vector3[] raw =
            {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };

            // Slightly stretch vertically like a tall anime crystal cluster
            for (int i = 0; i < raw.Length; i++)
            {
                Vector3 v = raw[i].normalized * (0.95f * radiusScale);
                v.y *= 1.24f;
                v.z *= 0.82f;
                raw[i] = v;
            }

            int[] idx =
            {
                0,11,5,  0,5,1,  0,1,7,  0,7,10,  0,10,11,
                1,5,9,   5,11,4, 11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,  3,2,6,  3,6,8,   3,8,9,
                4,9,5,   2,4,11, 6,2,10, 8,6,7,   9,8,1
            };

            // Flat-shaded faceted look
            Vector3[] verts = new Vector3[idx.Length];
            int[] tris = new int[idx.Length];
            Vector2[] uvs = new Vector2[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                verts[i] = raw[idx[i]];
                tris[i] = i;
                uvs[i] = new Vector2(verts[i].x * 0.5f + 0.5f, verts[i].y * 0.5f + 0.5f);
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
