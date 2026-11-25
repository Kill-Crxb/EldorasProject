using CrabSystem;
using UnityEngine;

// Character displacement field (staging). A compute pass keeps one world-space
// texture centred on the player: R grass trample, G fog stir, BA push direction
// in xz. Each channel fades at its own rate.
//
// Two kinds of mark. Every enabled DisplacementStamper draws a line as it moves,
// strength from its speed. Each melee Strike (forwarded by the attacker's
// stamper) starts two waves: one over the hit arc, and a smaller full-circle
// surge around the attacker. A strike's sweep picks the arc wave's form: a
// Radial strike sends a ring outward; a swept one sends a front across the arc
// the way the blade travels, pushing the fog along the swing. A landing sends a
// ring from the feet, scaled by how hard it was. Waves live a fraction of a
// second and are stamped every frame at their current place.
//
// With the fog material set, the fog marks also flow with the fog: they drift
// with its wind, and wherever its own noise billows in (density rising) the
// stir is filled back, so the rolling fog cleans the map as it comes.
//
// Grass and fog read the field through CrabDisplacement.hlsl; with no map
// running those globals read as off. Follow is only an override.
public class DisplacementMap : MonoBehaviour
{
    [SerializeField] DisplacementProfile profile;
    [SerializeField] ComputeShader compute;
    [SerializeField, Tooltip("Optional. Empty follows the player's stamper.")] Transform follow;
    [SerializeField, Tooltip("Optional. The ground fog material: fog marks drift with its wind and fill as its billows roll in.")]
    Material fogMaterial;

    struct Stamp
    {
        public Vector4 segment;
        public Vector4 shape;
    }

    struct WaveStamp
    {
        public Vector4 centreForward;
        public Vector4 ring;
        public Vector4 strength;
        public Vector4 falloff;
    }

    struct Wave
    {
        public Vector2 centre;
        public Vector2 forward;
        public float cosHalfArc;
        public float arcRadians;
        public float toRadius;
        public float sweep;
        public float age;
        public float duration;
        public float scale;
        public WaveShape shape;
    }

    const int StampStride = sizeof(float) * 8;
    const int WaveStride = sizeof(float) * 16;
    const int ThreadGroupSize = 8;
    // Below any real cosine, so the arc test passes all the way round.
    const float FullCircle = -2f;

    static readonly int PreviousId = Shader.PropertyToID("_Previous");
    static readonly int ResultId = Shader.PropertyToID("_Result");
    static readonly int StampsId = Shader.PropertyToID("_Stamps");
    static readonly int StampCountId = Shader.PropertyToID("_StampCount");
    static readonly int WavesId = Shader.PropertyToID("_Waves");
    static readonly int WaveCountId = Shader.PropertyToID("_WaveCount");
    static readonly int ScrollId = Shader.PropertyToID("_Scroll");
    static readonly int AreaId = Shader.PropertyToID("_Area");
    static readonly int FadeId = Shader.PropertyToID("_Fade");
    static readonly int DriftId = Shader.PropertyToID("_Drift");
    static readonly int FlowId = Shader.PropertyToID("_Flow");
    static readonly int FogNoiseId = Shader.PropertyToID("_FogNoise");
    static readonly int FogWindId = Shader.PropertyToID("_FogWind");
    static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    static readonly int WarpId = Shader.PropertyToID("_Warp");
    static readonly int WindId = Shader.PropertyToID("_Wind");
    static readonly int GlobalTexId = Shader.PropertyToID("_CrabDisplacementTex");
    static readonly int GlobalAreaId = Shader.PropertyToID("_CrabDisplacementArea");

    static DisplacementMap instance;

    RenderTexture current;
    RenderTexture next;
    ComputeBuffer stampBuffer;
    ComputeBuffer waveBuffer;
    Stamp[] stamps;
    Wave[] waves;
    WaveStamp[] waveStamps;
    int waveCount;
    Vector2Int centreTexel;
    float fogTimeBefore;
    bool fresh;

    // Entry point for a melee strike. Presentation only: nothing reads the field back.
    public static void Strike(StrikeArea area)
    {
        if (instance == null) return;
        instance.QueueStrike(area);
    }

    // Entry point for a landing; strength 0..1 as LandingImpactSystem reports it.
    public static void Land(Vector3 feet, float strength)
    {
        if (instance == null) return;
        WaveShape burst = instance.profile.landingBurst;
        instance.QueueWave(feet, Vector3.forward, 360f, burst.travel, strength, 0f, burst.duration, burst);
    }

    void OnEnable()
    {
        if (profile == null || compute == null)
        {
            Debug.LogError("DisplacementMap needs a profile and the compute shader.", this);
            enabled = false;
            return;
        }

        current = BuildTexture("DisplacementA");
        next = BuildTexture("DisplacementB");
        stamps = new Stamp[profile.maxStampers];
        stampBuffer = new ComputeBuffer(profile.maxStampers, StampStride);
        waves = new Wave[profile.maxWaves];
        waveStamps = new WaveStamp[profile.maxWaves];
        waveBuffer = new ComputeBuffer(profile.maxWaves, WaveStride);
        waveCount = 0;
        fogTimeBefore = Time.time;
        fresh = true;
        instance = this;
    }

    void OnDisable()
    {
        if (instance == this) instance = null;
        Shader.SetGlobalVector(GlobalAreaId, Vector4.zero);
        stampBuffer?.Release();
        waveBuffer?.Release();
        stampBuffer = null;
        waveBuffer = null;
        DestroyTexture(current);
        DestroyTexture(next);
        current = null;
        next = null;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector2Int scroll = Recentre();
        int stampCount = GatherStamps(dt);
        GatherWaves(dt);
        Step(scroll, stampCount, dt);
        (current, next) = (next, current);

        Shader.SetGlobalTexture(GlobalTexId, current);
        Shader.SetGlobalVector(GlobalAreaId, GlobalArea());
    }

    // The centre moves in whole texels so carried marks stay put in the world.
    // The first frame scrolls a full map width, which clears both textures.
    Vector2Int Recentre()
    {
        Vector3 p = CentrePosition();
        float texel = TexelSize();
        var snapped = new Vector2Int(Mathf.RoundToInt(p.x / texel), Mathf.RoundToInt(p.z / texel));
        Vector2Int scroll = fresh ? Vector2Int.one * profile.resolution : snapped - centreTexel;
        centreTexel = snapped;
        fresh = false;
        return scroll;
    }

    Vector3 CentrePosition()
    {
        if (follow != null) return follow.position;

        var movers = DisplacementStamper.Active;
        for (int i = 0; i < movers.Count; i++)
        {
            if (movers[i].IsPlayer) return movers[i].transform.position;
        }
        return transform.position;
    }

    int GatherStamps(float dt)
    {
        var movers = DisplacementStamper.Active;
        int count = 0;
        for (int i = 0; i < movers.Count && count < stamps.Length; i++)
        {
            float strength = movers[i].Advance(profile, dt, out Vector4 segment);
            if (strength <= 0f) continue;

            stamps[count].segment = segment;
            stamps[count].shape = new Vector4(movers[i].Radius, strength, 0f, 0f);
            count++;
        }
        return count;
    }

    void QueueStrike(StrikeArea area)
    {
        WaveShape wave = profile.strikeWave;
        WaveShape surge = profile.attackSurge;
        float sweep = SweepSign(area.sweep);
        float duration = sweep == 0f ? wave.duration : profile.strikeSweepSeconds;

        QueueWave(area.centre, area.forward, area.arc, area.radius + wave.travel, 1f, sweep, duration, wave);
        QueueWave(area.centre, area.forward, 360f, surge.travel, 1f, 0f, surge.duration, surge);
    }

    // Seen from above: +1 counter-clockwise, -1 clockwise, 0 a ring outward.
    static float SweepSign(StrikeSweep sweep)
    {
        if (sweep == StrikeSweep.LeftToRight) return -1f;
        if (sweep == StrikeSweep.RightToLeft) return 1f;
        return 0f;
    }

    // A full queue drops the new wave; at a fraction of a second each, it frees up fast.
    void QueueWave(Vector3 centre, Vector3 forward, float arc, float toRadius, float scale, float sweep, float duration, WaveShape shape)
    {
        if (waveCount == waves.Length) return;

        waves[waveCount] = new Wave
        {
            centre = new Vector2(centre.x, centre.z),
            forward = new Vector2(forward.x, forward.z).normalized,
            cosHalfArc = arc >= 360f ? FullCircle : Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad),
            arcRadians = arc * Mathf.Deg2Rad,
            toRadius = toRadius,
            sweep = sweep,
            age = 0f,
            duration = duration,
            scale = scale,
            shape = shape
        };
        waveCount++;
    }

    // Ages every wave, drops the finished ones (swap with the last) and writes the
    // live ones' stamps. Both forms ease out, so they slow as they go, and fade as they go.
    // A ring grows to its radius; a sweep keeps its full reach and moves its front, in
    // radians from the forward, from one edge of the arc to the other.
    void GatherWaves(float dt)
    {
        int i = 0;
        while (i < waveCount)
        {
            waves[i].age += dt;
            if (waves[i].age >= waves[i].duration)
            {
                waveCount--;
                waves[i] = waves[waveCount];
                continue;
            }

            waveStamps[i] = StampOf(waves[i]);
            i++;
        }
    }

    static WaveStamp StampOf(Wave wave)
    {
        float t = wave.age / wave.duration;
        float spread = 1f - (1f - t) * (1f - t);
        float fade = (1f - t) * wave.scale;
        float radius = wave.sweep == 0f ? wave.toRadius * spread : wave.toRadius;
        float front = wave.sweep * (wave.arcRadians * spread - wave.arcRadians * 0.5f);

        return new WaveStamp
        {
            centreForward = new Vector4(wave.centre.x, wave.centre.y, wave.forward.x, wave.forward.y),
            ring = new Vector4(radius, wave.shape.thickness, wave.cosHalfArc, wave.sweep),
            strength = new Vector4(wave.shape.grassStrength * fade, wave.shape.fogStrength * fade, front, 0f),
            falloff = new Vector4(wave.toRadius, wave.shape.falloff, 0f, 0f)
        };
    }

    void Step(Vector2Int scroll, int stampCount, float dt)
    {
        if (stampCount > 0) stampBuffer.SetData(stamps, 0, 0, stampCount);
        if (waveCount > 0) waveBuffer.SetData(waveStamps, 0, 0, waveCount);

        compute.SetTexture(0, PreviousId, current);
        compute.SetTexture(0, ResultId, next);
        compute.SetBuffer(0, StampsId, stampBuffer);
        compute.SetBuffer(0, WavesId, waveBuffer);
        compute.SetInt(StampCountId, stampCount);
        compute.SetInt(WaveCountId, waveCount);
        compute.SetVector(ScrollId, new Vector4(scroll.x, scroll.y, 0f, 0f));
        compute.SetVector(AreaId, Area());
        compute.SetVector(FadeId, new Vector4(dt / profile.grassFadeSeconds, dt / profile.fogFadeSeconds, 0f, 0f));
        SetFogFlow(dt);

        int groups = Mathf.CeilToInt(profile.resolution / (float)ThreadGroupSize);
        compute.Dispatch(0, groups, groups, 1);
    }

    // The same noise inputs and clock as GroundFogRenderer, so the refill follows
    // the billows on screen. Drift is in texels this frame.
    void SetFogFlow(float dt)
    {
        if (fogMaterial == null)
        {
            compute.SetVector(DriftId, Vector4.zero);
            compute.SetVector(FlowId, Vector4.zero);
            return;
        }

        Vector4 wind = fogMaterial.GetVector(WindId);
        float now = Time.time;
        float texelsPerMetre = 1f / TexelSize();

        compute.SetVector(DriftId, new Vector4(wind.x, wind.y, 0f, 0f) * (profile.fogDrift * dt * texelsPerMetre));
        compute.SetVector(FlowId, new Vector4(profile.fogRefill, 0f, 0f, 0f));
        compute.SetVector(FogWindId, wind);
        compute.SetVector(FogNoiseId, new Vector4(fogMaterial.GetFloat(NoiseScaleId), fogMaterial.GetFloat(WarpId), now, fogTimeBefore));
        fogTimeBefore = now;
    }

    float TexelSize()
    {
        return profile.halfExtent * 2f / profile.resolution;
    }

    Vector4 Area()
    {
        float texel = TexelSize();
        return new Vector4(centreTexel.x * texel, centreTexel.y * texel, profile.halfExtent, profile.resolution);
    }

    Vector4 GlobalArea()
    {
        float texel = TexelSize();
        return new Vector4(centreTexel.x * texel, centreTexel.y * texel, 1f / (profile.halfExtent * 2f), 1f);
    }

    RenderTexture BuildTexture(string label)
    {
        var rt = new RenderTexture(profile.resolution, profile.resolution, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
        {
            name = label,
            enableRandomWrite = true,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        return rt;
    }

    static void DestroyTexture(RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        Destroy(rt);
    }
}
