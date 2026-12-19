using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Bouncy, spinning faceted 3D crystal/ore gem dropped by mined blocks and cleaved geodes.
    /// Magnetically zips into the player's backpack with escalating musical pickup chimes!
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class OrePickup : MonoBehaviour
    {
        public static readonly List<OrePickup> ActivePickups = new List<OrePickup>();

        private static Mesh sharedCrystalMesh;
        private static readonly Dictionary<OreType, Material> sharedOreMats = new Dictionary<OreType, Material>();
        private static float lastPickupTime;
        private static int pickupStreak;

        public OreType oreType = OreType.Copper;
        public int valueOverride = 0;

        private Vector3 velocity;
        private float spawnAge;
        private float spinSpeed;
        private float bobSeed;
        private bool isBeingVacuumed;
        private bool isResting;
        private float vacuumSpeed = 24f;
        private Transform playerTransform;
        private float fullBagWarningCooldown;

        public static OrePickup Spawn(OreType type, Vector3 worldPos, Vector3 initialImpulse, float valueMultiplier = 1f)
        {
            OreDefinition def = MiningCatalog.GetOre(type);

            GameObject obj = new GameObject($"Ore_{def.displayName}");
            obj.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            obj.transform.localScale = Vector3.one * def.gemScale;
            obj.layer = LayerMask.NameToLayer("Ignore Raycast");

            MeshFilter mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateCrystalMesh();

            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateOreMaterial(type, def);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Sparkling comet tail when zipping to the player!
            TrailRenderer tr = obj.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = def.gemScale * 0.65f;
            tr.endWidth = 0.01f;
            tr.sharedMaterial = AnimeVFXLibrary.GlowOrbMat;
            tr.startColor = def.baseColor;
            tr.endColor = new Color(def.baseColor.r, def.baseColor.g, def.baseColor.b, 0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sortingOrder = 16;

            OrePickup pickup = obj.AddComponent<OrePickup>();
            pickup.oreType = type;
            pickup.valueOverride = Mathf.Max(1, Mathf.RoundToInt(def.baseValue * valueMultiplier));
            pickup.velocity = new Vector3(initialImpulse.x, initialImpulse.y, 0f);
            pickup.spinSpeed = Random.Range(155f, 260f) * (Random.value > 0.5f ? 1f : -1f);
            pickup.bobSeed = Random.Range(0f, 10f);
            return pickup;
        }

        private void OnEnable()
        {
            ActivePickups.Add(this);
        }

        private void OnDisable()
        {
            ActivePickups.Remove(this);
        }

        public void TriggerVacuumPull(float speed = 30f)
        {
            isBeingVacuumed = true;
            isResting = false;
            vacuumSpeed = Mathf.Max(vacuumSpeed, speed);
        }

        private void Update()
        {
            if (GamePauseMenu.IsPaused) return;

            float dt = Time.deltaTime;
            spawnAge += dt;
            if (fullBagWarningCooldown > 0f) fullBagWarningCooldown -= dt;

            // Rotate crisply like a glittering arcade gem
            transform.Rotate(0f, spinSpeed * dt, spinSpeed * 0.28f * dt, Space.Self);

            if (playerTransform == null)
            {
                var ctrl = FindAnyObjectByType<Karlson2DController>();
                if (ctrl != null) playerTransform = ctrl.transform;
            }

            MiningProgressionManager prog = MiningProgressionManager.Instance;
            bool canCollect = prog == null || !prog.IsBackpackFull;

            if (playerTransform != null)
            {
                Vector3 playerCenter = playerTransform.position + Vector3.up * 0.95f;
                Vector3 toPlayer = playerCenter - transform.position;
                toPlayer.z = 0f;
                float dist = toPlayer.magnitude;

                float magnetRadius = prog != null ? prog.MagnetRadius : 2.9f;

                if ((isBeingVacuumed || (spawnAge >= 0.18f && dist <= magnetRadius)) && canCollect)
                {
                    isBeingVacuumed = true;
                    float pullSpeed = Mathf.Lerp(14f, vacuumSpeed, Mathf.Clamp01((spawnAge - 0.1f) * 2.5f));
                    Vector3 step = toPlayer.normalized * pullSpeed * dt;
                    if (step.magnitude >= dist || dist < 0.72f)
                    {
                        Collect(prog);
                        return;
                    }
                    transform.position += step;
                    return;
                }
                else if (!canCollect && dist <= 2.1f && fullBagWarningCooldown <= 0f)
                {
                    fullBagWarningCooldown = 2.4f;
                    isBeingVacuumed = false;
                    MiningHUDAndShopUI.SpawnFloatingText(transform.position + Vector3.up * 0.6f, "BAG FULL!", new Color(1f, 0.55f, 0.25f));
                }
            }

            // Skip expensive per-frame raycast once gem has settled peacefully on cavern floor!
            if (isResting)
            {
                Vector3 rp = transform.position;
                rp.y += Mathf.Sin(Time.time * 4.5f + bobSeed) * 0.0018f;
                transform.position = rp;
                if (spawnAge > 120f) Destroy(gameObject);
                return;
            }

            // Simple crisp 2.5D bounce physics against ground/blocks
            velocity.y -= 24f * dt;
            Vector3 nextPos = transform.position + velocity * dt;
            nextPos.z = 0f;

            // Floor check
            if (velocity.y < 0f && Physics.Raycast(transform.position + Vector3.up * 0.15f, Vector3.down, out RaycastHit hit, Mathf.Abs(velocity.y * dt) + 0.34f, ~LayerMask.GetMask("Ignore Raycast", "Player")))
            {
                nextPos.y = hit.point.y + 0.22f;
                if (Mathf.Abs(velocity.y) > 3.2f)
                {
                    velocity.y = -velocity.y * 0.36f;
                    velocity.x *= 0.72f;
                }
                else
                {
                    velocity = Vector3.zero;
                    isResting = true;
                }
            }
            else
            {
                velocity.x *= (1f - 1.5f * dt);
            }

            transform.position = nextPos;

            // Safety lifetime so hundreds of uncollected surface gems don't linger forever
            if (spawnAge > 120f)
                Destroy(gameObject);
        }

        private void Collect(MiningProgressionManager prog)
        {
            OreDefinition def = MiningCatalog.GetOre(oreType);
            int val = valueOverride > 0 ? valueOverride : def.baseValue;

            if (prog != null)
            {
                if (!prog.TryAddOreToBackpack(oreType, val))
                {
                    isBeingVacuumed = false;
                    return;
                }
            }

            if (Time.unscaledTime - lastPickupTime < 0.65f)
                pickupStreak = Mathf.Min(14, pickupStreak + 1);
            else
                pickupStreak = 0;
            lastPickupTime = Time.unscaledTime;

            AnimeAudioManager.PlayGemPickup(pickupStreak);

            AnimeVFXLibrary.SpawnImpactFlare(
                transform.position + Vector3.back * 0.2f,
                def.glowHDR,
                def.baseColor * 2.2f,
                0.75f,
                0.14f,
                withDistortionRing: false
            );

            MiningHUDAndShopUI.SpawnFloatingText(
                transform.position + Vector3.up * 0.45f,
                $"+{def.displayName}",
                def.baseColor
            );

            Destroy(gameObject);
        }

        private static Mesh GetOrCreateCrystalMesh()
        {
            if (sharedCrystalMesh != null) return sharedCrystalMesh;

            // Sharp faceted bipyramid crystal gem (6-sided, crisp flat normals!)
            Mesh mesh = new Mesh { name = "FacetedOreCrystal" };
            int sides = 6;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 top = new Vector3(0f, 1.0f, 0f);
            Vector3 bottom = new Vector3(0f, -0.88f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.68f, 0.08f, Mathf.Sin(a0) * 0.68f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.68f, 0.08f, Mathf.Sin(a1) * 0.68f);

                int idx = verts.Count;
                verts.Add(top); verts.Add(p1); verts.Add(p0);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);

                int idx2 = verts.Count;
                verts.Add(bottom); verts.Add(p0); verts.Add(p1);
                tris.Add(idx2); tris.Add(idx2 + 1); tris.Add(idx2 + 2);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            sharedCrystalMesh = mesh;
            return sharedCrystalMesh;
        }

        private static Material GetOrCreateOreMaterial(OreType type, OreDefinition def)
        {
            if (sharedOreMats.TryGetValue(type, out Material existing) && existing != null)
                return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = def.baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", def.baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.92f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.35f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", def.baseColor * 1.45f);
            }
            sharedOreMats[type] = mat;
            return mat;
        }
    }
}
