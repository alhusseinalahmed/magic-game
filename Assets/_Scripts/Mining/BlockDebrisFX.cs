using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MagicGame.Mining
{
    /// <summary>
    /// Tactile physical 3D rock/soil chunk shattering & cozy dust plumes for mining blocks!
    /// Spawns lightweight tumbling low-poly faceted rock shards that bounce off cavern floors
    /// and smoothly shrink away (zero Collider/Rigidbody trip hazards, zero GC churn via shared meshes).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class BlockDebrisFX : MonoBehaviour
    {
        private static BlockDebrisFX instance;
        private static Mesh[] rockMeshes;
        private static Material sharedDustMat;
        private static Material sharedChunkMat;

        private struct ActiveChunk
        {
            public Transform tf;
            public MeshRenderer mr;
            public Vector3 vel;
            public Vector3 rotSpeed;
            public Vector3 startScale;
            public float age;
            public float lifetime;
        }

        private readonly List<ActiveChunk> activeChunks = new List<ActiveChunk>(128);
        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static BlockDebrisFX EnsureInstance()
        {
            if (instance != null) return instance;
            GameObject host = new GameObject("[BlockDebrisFX]");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<BlockDebrisFX>();
            return instance;
        }

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            EnsureSharedAssets();
        }

        private static void EnsureSharedAssets()
        {
            if (rockMeshes == null)
            {
                rockMeshes = new Mesh[3];
                rockMeshes[0] = BuildFacetedRockMesh(11, 0.24f);
                rockMeshes[1] = BuildFacetedRockMesh(29, 0.20f);
                rockMeshes[2] = BuildFacetedRockMesh(53, 0.27f);
            }

            if (sharedChunkMat == null)
            {
                Shader s = Shader.Find("MagicGame/StylizedLowPolyToon") ?? Shader.Find("Universal Render Pipeline/Lit");
                sharedChunkMat = new Material(s);
                if (sharedChunkMat.HasProperty("_BaseColor")) sharedChunkMat.SetColor("_BaseColor", Color.white);
                if (sharedChunkMat.HasProperty("_ShadowColor")) sharedChunkMat.SetColor("_ShadowColor", new Color(0.36f, 0.30f, 0.42f, 1f));
                if (sharedChunkMat.HasProperty("_RimStrength")) sharedChunkMat.SetFloat("_RimStrength", 0.16f);
            }

            if (sharedDustMat == null)
            {
                Shader s = Shader.Find("MagicGame/AnimeSoftParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
                sharedDustMat = new Material(s);
                if (sharedDustMat.HasProperty("_ShapeMode")) sharedDustMat.SetFloat("_ShapeMode", 0f);
                if (sharedDustMat.HasProperty("_CoreBoost")) sharedDustMat.SetFloat("_CoreBoost", 0.05f);
                if (sharedDustMat.HasProperty("_SrcBlend")) sharedDustMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (sharedDustMat.HasProperty("_DstBlend")) sharedDustMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (sharedDustMat.HasProperty("_TintColor")) sharedDustMat.SetColor("_TintColor", new Color(0.86f, 0.78f, 0.68f, 0.75f));
            }
        }

        /// <summary>
        /// Spawns crisp rock chips + soft earthen dust puff on every pickaxe impact!
        /// </summary>
        public static void SpawnBlockChip(Vector3 center, Vector3 hitDir, Color primaryCol, Color accentCol)
        {
            var fx = EnsureInstance();
            fx.SpawnRockChunks(center, -hitDir, primaryCol, accentCol, count: 4, speedMin: 2.8f, speedMax: 6.4f, scaleMult: 0.72f);
            fx.SpawnDustPlume(center, primaryCol, count: 7, scaleMin: 0.26f, scaleMax: 0.54f, speed: 2.8f);
        }

        /// <summary>
        /// Spawns a rich chunky 3D rubble shatter + cozy expanding dust cloud when a block breaks!
        /// </summary>
        public static void SpawnBlockShatter(Vector3 center, Vector3 hitDir, Color primaryCol, Color secondaryCol, bool isOre)
        {
            var fx = EnsureInstance();
            int chunkCount = isOre ? 11 : 9;
            fx.SpawnRockChunks(center, hitDir, primaryCol, secondaryCol, count: chunkCount, speedMin: 3.4f, speedMax: 8.8f, scaleMult: 1.05f);
            fx.SpawnDustPlume(center, Color.Lerp(primaryCol, new Color(0.88f, 0.80f, 0.68f), 0.45f), count: 14, scaleMin: 0.42f, scaleMax: 0.92f, speed: 4.2f);
        }

        private void SpawnRockChunks(Vector3 origin, Vector3 biasDir, Color colA, Color colB, int count, float speedMin, float speedMax, float scaleMult)
        {
            EnsureSharedAssets();
            Vector3 bias = biasDir;
            bias.z = 0f;
            if (bias.sqrMagnitude > 0.01f) bias.Normalize();

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("RockChunk");
                go.transform.SetParent(transform, false);
                go.transform.position = origin + new Vector3(Random.Range(-0.42f, 0.42f), Random.Range(-0.42f, 0.42f), Random.Range(-0.95f, -0.35f));
                go.transform.rotation = Random.rotation;

                float s = Random.Range(0.75f, 1.38f) * scaleMult;
                Vector3 startScale = new Vector3(s * Random.Range(0.8f, 1.25f), s * Random.Range(0.7f, 1.15f), s * Random.Range(0.8f, 1.2f));
                go.transform.localScale = startScale;

                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = rockMeshes[Random.Range(0, rockMeshes.Length)];

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedChunkMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Color c = Color.Lerp(colA, colB, Random.value) * Random.Range(0.84f, 1.16f);
                c.a = 1f;
                mpb.Clear();
                mpb.SetColor(BaseColorId, c);
                mpb.SetColor(ColorId, c);
                mr.SetPropertyBlock(mpb);

                Vector3 vel = new Vector3(
                    Random.Range(-1f, 1f) + bias.x * 0.45f,
                    Random.Range(0.45f, 1.35f) + Mathf.Max(0f, bias.y * 0.35f),
                    Random.Range(-0.55f, 0.15f)
                ).normalized * Random.Range(speedMin, speedMax);

                activeChunks.Add(new ActiveChunk
                {
                    tf = go.transform,
                    mr = mr,
                    vel = vel,
                    rotSpeed = new Vector3(Random.Range(-420f, 420f), Random.Range(-420f, 420f), Random.Range(-420f, 420f)),
                    startScale = startScale,
                    age = 0f,
                    lifetime = Random.Range(0.55f, 0.98f)
                });
            }
        }

        private void SpawnDustPlume(Vector3 origin, Color tint, int count, float scaleMin, float scaleMax, float speed)
        {
            GameObject dustObj = new GameObject("CozyBlockDust");
            dustObj.transform.position = origin + Vector3.back * 0.65f;

            ParticleSystem ps = dustObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(scaleMin, scaleMax);
            main.gravityModifier = -0.18f; // Cozy gentle upward dust drift!
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            Color softTint = Color.Lerp(tint, new Color(0.92f, 0.86f, 0.76f), 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(softTint.r, softTint.g, softTint.b, 0.72f),
                new Color(tint.r, tint.g, tint.b, 0.55f)
            );

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.48f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.55f));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(softTint, 0f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = g;

            var ren = ps.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = sharedDustMat;
            ren.sortingOrder = 19;

            ps.Emit(count);
            Destroy(dustObj, 1.0f);
        }

        private void Update()
        {
            if (activeChunks.Count == 0) return;

            float dt = Time.deltaTime;
            int mask = ~LayerMask.GetMask("Ignore Raycast", "Player");

            for (int i = activeChunks.Count - 1; i >= 0; i--)
            {
                ActiveChunk c = activeChunks[i];
                if (c.tf == null)
                {
                    activeChunks.RemoveAt(i);
                    continue;
                }

                c.age += dt;
                if (c.age >= c.lifetime)
                {
                    Destroy(c.tf.gameObject);
                    activeChunks.RemoveAt(i);
                    continue;
                }

                c.vel.y -= 24f * dt;
                Vector3 pos = c.tf.position;
                Vector3 nextPos = pos + c.vel * dt;

                // Lightweight floor bounce so rubble physically clatters on mined tunnels!
                if (c.vel.y < 0f && Physics.Raycast(pos, Vector3.down, out RaycastHit hit, Mathf.Abs(c.vel.y * dt) + 0.16f, mask, QueryTriggerInteraction.Ignore))
                {
                    nextPos.y = hit.point.y + 0.10f;
                    c.vel.y = Mathf.Abs(c.vel.y) > 2.2f ? -c.vel.y * 0.34f : 0f;
                    c.vel.x *= 0.62f;
                    c.vel.z *= 0.62f;
                    c.rotSpeed *= 0.65f;
                }

                c.tf.position = nextPos;
                c.tf.Rotate(c.rotSpeed * dt, Space.Self);

                // Smooth shrink-out during last 35% of lifetime
                float fadeStart = c.lifetime * 0.65f;
                if (c.age > fadeStart)
                {
                    float u = 1f - Mathf.Clamp01((c.age - fadeStart) / (c.lifetime - fadeStart));
                    c.tf.localScale = c.startScale * (u * u);
                }

                activeChunks[i] = c;
            }
        }

        private static Mesh BuildFacetedRockMesh(int seed, float radius)
        {
            Mesh mesh = new Mesh { name = $"FacetedRockShard_{seed}" };
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] raw =
            {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };

            var rng = new System.Random(seed);
            for (int i = 0; i < raw.Length; i++)
            {
                float jitter = (float)(0.72 + rng.NextDouble() * 0.56);
                raw[i] = raw[i].normalized * radius * jitter;
            }

            int[] idx =
            {
                0,11,5,  0,5,1,  0,1,7,  0,7,10,  0,10,11,
                1,5,9,   5,11,4, 11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,  3,2,6,  3,6,8,   3,8,9,
                4,9,5,   2,4,11, 6,2,10, 8,6,7,   9,8,1
            };

            Vector3[] verts = new Vector3[idx.Length];
            int[] tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                verts[i] = raw[idx[i]];
                tris[i] = i;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
