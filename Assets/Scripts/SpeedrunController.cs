using UnityEngine;
using UnityEngine.SceneManagement;

// Hibrit FPS hareketi: Source zemini (sürtünme + bhop, surf) + Titanfall/CPM tarzı hava kontrolü + slide, wall run.
// Kural: oyuncu hızını asla beklenmedik şekilde kaybetmez; havada her zaman yön verebilir ve yürüme hızına geri dönebilir.
// Kurulum: Player'a CharacterController + bu script. Kamera "cam"a (boşsa child/Main Camera bulunur ve Player'a bağlanır).
// Player scale'i 1,1,1 olmalı. Active Input Handling: "Both".
[RequireComponent(typeof(CharacterController))]
public class SpeedrunController : MonoBehaviour
{
    public Transform cam;
    public float sensitivity = 2f;

    [Header("Hareket (m/s) - parantezde CS:S karşılığı")]
    public float maxSpeed = 10f;        // 250u
    public float groundAccel = 14f;    // sv_accelerate
    public float airAccel = 14f;       // sv_airaccelerate: air strafe (mouse + A/D) ile hız kazanma gücü
    public float airSpeedCap = 1.1f;   // 30u: air strafe ile hız kazanmanın sırrı
    public float airControl = 20f;     // yavaşken havada geri hızlanma (m/s²) + sadece W basılıyken mouse ile hızı koruyarak dönme (CPM)
    public float airBrake = 0.25f;     // havada S'e basınca Source frenin bu kadarı (1 = sert fren, havada asılı kalırsın)
    public float friction = 6f;
    public float overspeedFriction = 2f; // maxSpeed'in üstündeyken tuşa basıyorsan sürtünme: hız ani kesilmez ama yerde buz gibi kaymazsın
    public float landGrace = 0.1f;     // inişten sonra bu süre sürtünme yok: bhop zamanlaması affedici olur (Apex/Source)
    public float stopSpeed = 3.5f;
    public float gravity = 28f;
    public float jumpSpeed = 9f;
    public bool autoBhop = true;       // tuşu basılı tut = her inişte zıpla
    public float maxGroundAngle = 45f; // daha dik yüzey = surf rampası
    public float jumpBuffer = 0.12f;   // yere değmeden az önce basılan zıplamayı hatırla
    public float coyoteTime = 0.1f;    // kenardan çıktıktan kısa süre sonra da zıplayabil

    [Header("Slide (Ctrl / C)")]
    public float slideStartSpeed = 6f;
    public float slideBoost = 6f;
    public float slideBoostCooldown = 1f;
    public float slideDecel = 6f;      // düzde sabit yavaşlama (m/s²): hızlıyken de slide uzun sürer. S'e basınca 3 katı (fren)
    public float slideEndSpeed = 4f;
    public float slideTurn = 60f;      // A/D ile hızı bozmadan saniyede bu kadar derece dönersin
    public float slideLandBoost = 0.3f; // Ctrl basılı inersen düşüş hızının bu kadarı ileri hıza dönüşür
    public float slideAirGrace = 0.08f; // rampa/kenar geçişinde slide'ın tek karelik kopmalarda titremesini önler
    public float crouchHeight = 1f;
    public float crouchSpeed = 5f;

    [Header("Wall run")]
    public float wallRunMinSpeed = 7f;
    public float wallRunSpeed = 13f;     // W ile bu hıza kadar hızlanır, üstündeysen hız korunur
    public float wallRunAccel = 10f;
    public float wallJumpOut = 6f;      // duvardan uzağa itiş
    public float wallJumpForward = 4f;  // koşu yönünde ek hız: duvarın ötesine uçarsın
    public float wallCoyoteTime = 0.16f; // duvar koşusu bittikten sonra wall jump toleransı
    public float wallJumpCooldown = 0.14f; // zıplama sonrası aynı duvara geri yapışmayı önleme
    [Range(0f, 1f)] public float wallJumpLookAssist = 0.35f; // 0: sadece duvar normali, 1: bakış yönüne güçlü çekim
    public float wallCamOffset = 0.5f;  // wall run'da kamera duvardan bu kadar uzaklaşır (içine girmesin)
    public float wallCheckDist = 0.4f;
    public float wallRunTilt = 12f;
    public LayerMask wallRunLayers;    // sadece bu layer'larda wall run olur; boşsa "WallRun" layer'ı aranır

    [Header("Zone layer'ları (objenin Layer'ı türünü belirler)")]
    public LayerMask jumpLayers;
    public LayerMask boostLayers;
    public LayerMask slowLayers;
    public LayerMask killLayers;
    public LayerMask checkpointLayers;
    public LayerMask nextLevelLayers;
    public float defaultJump = 18f;    // fırlatma hızı (m/s)
    public float defaultBoost = 28f;   // otomatik bakış yönü boost hızı (m/s) - ZoneSettings.value ile aynı mantık
    public float boostAccel = 70f;     // boost hedefine ne hızlı çeker (m/s²)
    public float boostCarryFactor = 0.5f; // zone hızının üstünde girenlerin ekstra hızının ne kadarı korunup eklensin
    public bool boostWorksInAir = true; // açıksa havadayken de bakış yönüne otomatik hız verir
    public float defaultSlow = 3f;     // slow hız sınırı (m/s)
    public float slowDecel = 30f;      // sınırın üstündeki hız ne hızlı erir (m/s²)
    public float zoneReach = 0.15f;    // zone'a bu kadar yakınken de değmiş sayılır
    public LevelEndPanel endPanel;     // NextLevel'a değince açılan panel; boşsa direkt sonraki bölüme geçer
    public GameObject pausePanel;      // PAUSE: ESC'de açılan panel (inspector'dan ata)

    [Header("Kamera hissi")]
    public float baseFov = 75f;        // Unity FOV dikeydir: 75 ≈ 106 yatay (16:9)
    public float maxFovAdd = 20f;
    public float strafeTilt = 2f;
    public float slideTilt = 4f;
    public float bobAmount = 0.05f;
    public float bobStepsPerMeter = 0.45f;
    public float landDip = 0.15f;
    public float slideShake = 0.015f;
    public AudioSource wind;           // opsiyonel rüzgar loop'u
    public AudioClip windClip;         // wind AudioSource'da clip boşsa buradan atanır
    public AudioSource sfx;            // opsiyonel: zıplama/iniş sesleri buradan çalar
    public AudioSource slideSource;    // opsiyonel: sadece slide boyunca çalan loop kaynağı (boşsa otomatik açılır)
    public AudioClip jumpClip, landClip, slideClip;
    public float jumpKick = 0.5f;      // zıplarken kameranın yukarı sıçraması

    [Header("Sesler (Adım & Rüzgar)")]
    public AudioClip[] stepClips;      // 4 ayrı adım sesi
    public float stepVolume = 0.85f;
    public float stepDistance = 2.4f;  // her kaç metrede bir adım sesi çalsın
    public float slideVolume = 0.8f;
    public float windStartSpeed = 10f; // rüzgarın duyulmaya başladığı hız (m/s)
    public float windMaxSpeed = 26f;   // rüzgarın tepeye çıktığı hız (m/s)
    public float windMaxVolume = 0.85f;

    CharacterController cc;
    Camera camComp;
    Vector3 vel, groundNormal = Vector3.up;
    bool grounded, sliding, wallRunning;
    float pitch, roll, standHeight, feetY;
    float jumpBufferTimer, coyoteTimer, slideAirTimer, slideBoostTimer, launchTimer, lastFallSpeed;
    float wallCoyoteTimer, wallJumpCdTimer;

    Vector3 wallNormal, lastWallNormal, coyoteWallNormal;
    float wallSide, coyoteWallSide;

    readonly Collider[] zoneHits = new Collider[16];
    Collider activeJumpPad, activeCheckpoint, activeBoostZone;
    Vector3 spawnPos;
    float spawnYaw;
    bool onBoost, loadingNextLevel, finished;
    bool paused; // PAUSE
    Vector3 boostDir;
    float boostGoalSpeed;
    float speedLimit; // slow zone sınırı, yoksa float.MaxValue

    float runTime, splitTime;
    bool running;
    Vector3 startPos;
    float startYaw;

    float wallPush, groundTime, camClipDist = -1f;
    float bobTimer, bobWeight, landOffset, landVel, fovKick;

    int lastStepIndex = -1;
    float stepDistAccum;
    bool warnedMissingSfx, warnedMissingWindClip;

    float HorizontalSpeed => new Vector3(vel.x, 0, vel.z).magnitude;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.slopeLimit = maxGroundAngle;
        if (wallRunLayers == 0) wallRunLayers = LayerMask.GetMask("WallRun");
        if (nextLevelLayers == 0) nextLevelLayers = LayerMask.GetMask("NextLevel");
        standHeight = cc.height;
        crouchHeight = Mathf.Clamp(crouchHeight, cc.radius * 2f + 0.01f, standHeight);
        feetY = cc.center.y - cc.height * 0.5f;
        spawnPos = startPos = transform.position;
        spawnYaw = startYaw = transform.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;

        if (!cam) cam = GetComponentInChildren<Camera>()?.transform ?? Camera.main?.transform;
        if (!cam) { Debug.LogError("SpeedrunController: kamera yok, 'cam' alanına sürükle.", this); enabled = false; return; }
        if (!cam.IsChildOf(transform)) cam.SetParent(transform, false);
        camComp = cam.GetComponent<Camera>();
        if (camComp) { camComp.fieldOfView = baseFov; camComp.nearClipPlane = 0.05f; }

        SetupAudio();
        if (pausePanel) pausePanel.SetActive(false); // PAUSE
    }

    // PAUSE: panelindeki "Devam" butonunun OnClick'ine bunu bağla (bool kutusu boş = false)
    public void SetPaused(bool value)
    {
        paused = value;
        Time.timeScale = value ? 0f : 1f;
        AudioListener.pause = value;
        Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = value;
        if (pausePanel) pausePanel.SetActive(value);
    }

    // PAUSE: paused halde sahne değişirse oyun donuk kalmasın
    void OnDestroy()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void SetupAudio()
    {
        if (!sfx)
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.loop = false;
            sfx.spatialBlend = 0f;
            sfx.volume = 1f;
        }
        else
        {
            sfx.mute = false;
            sfx.spatialBlend = 0f;
        }

        if (!slideSource)
        {
            slideSource = gameObject.AddComponent<AudioSource>();
            slideSource.playOnAwake = false;
            slideSource.loop = true;
            slideSource.spatialBlend = 0f;
            slideSource.volume = slideVolume;
        }
        else
        {
            slideSource.playOnAwake = false;
            slideSource.loop = true;
            slideSource.mute = false;
            slideSource.spatialBlend = 0f;
            slideSource.volume = slideVolume;
        }

        if (wind)
        {
            if (!wind.clip && windClip) wind.clip = windClip;
            wind.loop = true;
            wind.playOnAwake = false;
            wind.mute = false;
            wind.spatialBlend = 0f;
            wind.volume = 0f;
            if (wind.clip && !wind.isPlaying) wind.Play();
        }
        else if (windClip)
        {
            wind = gameObject.AddComponent<AudioSource>();
            wind.clip = windClip;
            wind.loop = true;
            wind.playOnAwake = false;
            wind.spatialBlend = 0f;
            wind.volume = 0f;
            wind.Play();
        }
    }

    void Update()
    {
        if (finished)
        {
            StopSlideSound();
            return;
        }

        // PAUSE
        if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!paused);
        if (paused) return;

        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        if (Input.GetKeyDown(KeyCode.R))
        {
            spawnPos = startPos; spawnYaw = startYaw; activeCheckpoint = null; activeBoostZone = null;
            runTime = splitTime = 0; running = false;
            Respawn();
            return;
        }

        transform.Rotate(0, Input.GetAxisRaw("Mouse X") * sensitivity, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -89f, 89f);
        float strafe = Input.GetAxisRaw("Horizontal");
        float forward = Input.GetAxisRaw("Vertical");
        if (!running && (strafe != 0 || forward != 0 || Input.GetButtonDown("Jump") || onBoost)) running = true;
        if (running) runTime += dt;
        bool crouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        jumpBufferTimer = Input.GetButtonDown("Jump") ? jumpBuffer : jumpBufferTimer - dt;
        bool jump = jumpBufferTimer > 0 || (autoBhop && Input.GetButton("Jump"));

        launchTimer -= dt;
        slideBoostTimer -= dt;
        wallCoyoteTimer -= dt;
        wallJumpCdTimer -= dt;

        bool wasGrounded = grounded;
        CheckGround();
        if (ApplyZones())
        {
            StopSlideSound();
            return;
        }
        if (grounded && !wasGrounded)
        {
            float fall = Mathf.Max(lastFallSpeed - 4f, 0);
            landVel -= fall * landDip;
            Vector3 h = new Vector3(vel.x, 0, vel.z);
            if (crouchHeld && h.sqrMagnitude > 1f) vel += h.normalized * (fall * slideLandBoost);
            if (fall > 0) Play(landClip, Mathf.Clamp01(fall / 10f));
            stepDistAccum = stepDistance * 0.7f;
        }
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - dt;
        groundTime = grounded ? groundTime + dt : 0;
        if (grounded) slideAirTimer = slideAirGrace;
        else slideAirTimer -= dt;

        if (grounded && crouchHeld && !sliding && HorizontalSpeed > slideStartSpeed) StartSlide();
        if (sliding && (!crouchHeld || slideAirTimer <= 0f || HorizontalSpeed < slideEndSpeed)) sliding = false;

        bool didWallJump = false;
        if (grounded)
        {
            wallRunning = false;
            wallCoyoteTimer = 0f;
            lastWallNormal = Vector3.zero;
        }
        else
        {
            if (wallJumpCdTimer <= 0f)
                UpdateWallRun(strafe, forward, Input.GetButton("Jump"));

            bool jumpTrigger = Input.GetButtonDown("Jump") || Input.GetButtonUp("Jump") || jumpBufferTimer > 0f;
            if (wallJumpCdTimer <= 0f && jumpTrigger && (wallRunning || wallCoyoteTimer > 0f))
            {
                Vector3 n = wallRunning ? wallNormal : coyoteWallNormal;
                float side = wallRunning ? wallSide : coyoteWallSide;
                WallJump(n, side);
                didWallJump = true;
            }
        }

        if (!wallRunning && !didWallJump && jump && coyoteTimer > 0)
        {
            vel.y = jumpSpeed;
            landVel += jumpKick;
            fovKick = Mathf.Max(fovKick, 2f);
            Play(jumpClip, 0.6f);
            grounded = sliding = false;
            slideAirTimer = 0f;
            coyoteTimer = jumpBufferTimer = 0;
        }

        Vector3 wishDir = transform.right * strafe + transform.forward * forward;
        bool crouched = cc.height < standHeight - 0.05f;
        float wishSpeed = Mathf.Min(wishDir.magnitude, 1f) * (crouched && !sliding ? crouchSpeed : maxSpeed);
        wishDir.Normalize();

        if (grounded)
        {
            if (sliding) SlideMove(wishDir, dt);
            else
            {
                if (groundTime > landGrace && !onBoost) ApplyFriction(friction, wishSpeed > 0.1f, dt);
                Accelerate(wishDir, wishSpeed, wishSpeed, groundAccel, dt);
            }
            vel = Vector3.ProjectOnPlane(vel, groundNormal);
        }
        else if (wallRunning) WallRunMove(dt);
        else AirMove(wishDir, wishSpeed, strafe == 0 && forward > 0, dt);

        ApplyBoostAndSlow(dt);
        cc.Move(vel * dt);
        UpdateSlideSound();
        UpdateFootsteps(dt);
        UpdateCrouch(crouchHeld || sliding, dt);
        UpdateCamera(strafe, dt);
    }

    void UpdateSlideSound()
    {
        if (!slideSource || !slideClip) return;

        bool activeSlide = sliding && grounded && HorizontalSpeed > slideEndSpeed * 0.6f;
        if (activeSlide)
        {
            if (slideSource.clip != slideClip) slideSource.clip = slideClip;
            slideSource.volume = Mathf.Clamp01(slideVolume * Mathf.Clamp01(HorizontalSpeed / maxSpeed));
            slideSource.pitch = Mathf.Clamp(0.85f + HorizontalSpeed / (maxSpeed * 3f), 0.85f, 1.25f);
            if (!slideSource.isPlaying) slideSource.Play();
        }
        else
        {
            StopSlideSound();
        }
    }

    void StopSlideSound()
    {
        if (slideSource && slideSource.isPlaying)
            slideSource.Stop();
    }

    void UpdateFootsteps(float dt)
    {
        bool canStep = ((grounded && !sliding) || wallRunning) && HorizontalSpeed > 1.2f;
        if (!canStep) return;

        stepDistAccum += HorizontalSpeed * dt;
        if (stepDistAccum >= stepDistance)
        {
            stepDistAccum = 0f;
            PlayFootstep();
        }
    }

    void Accelerate(Vector3 dir, float targetSpeed, float scaleSpeed, float accel, float dt)
    {
        float add = targetSpeed - Vector3.Dot(vel, dir);
        if (add > 0) vel += Mathf.Min(accel * scaleSpeed * dt, add) * dir;
    }

    void AirMove(Vector3 wishDir, float wishSpeed, bool forwardOnly, float dt)
    {
        vel.y -= gravity * dt;
        lastFallSpeed = -vel.y;
        if (wishSpeed < 0.1f) return;

        Vector3 hv = new Vector3(vel.x, 0, vel.z);
        float speed = hv.magnitude;

        if (speed < wishSpeed)
            hv = Vector3.MoveTowards(hv, wishDir * wishSpeed, airControl * dt);
        else if (forwardOnly)
            hv = Vector3.RotateTowards(hv, wishDir, airControl / Mathf.Max(speed, 0.001f) * dt, 0f);
        else
        {
            float dot = Vector3.Dot(hv, wishDir);
            float brake = speed > 0.001f ? Mathf.Lerp(1f, airBrake, Mathf.InverseLerp(0.5f, 1f, -dot / speed)) : 1f;
            float add = Mathf.Min(wishSpeed, airSpeedCap) - dot;
            if (add > 0) hv += wishDir * Mathf.Min(airAccel * wishSpeed * brake * dt, add);
        }

        vel.x = hv.x;
        vel.z = hv.z;
    }

    void ApplyFriction(float f, bool holdingInput, float dt)
    {
        float speed = vel.magnitude;
        if (speed < 0.001f) { vel = Vector3.zero; return; }
        if (holdingInput && speed > maxSpeed) f = Mathf.Min(f, overspeedFriction);
        vel *= Mathf.Max(speed - Mathf.Max(speed, stopSpeed) * f * dt, 0) / speed;
    }

    void CheckGround()
    {
        grounded = false;
        groundNormal = Vector3.up;
        if (launchTimer > 0 || vel.y > jumpSpeed * 0.5f) return;

        float castDist = cc.height * 0.5f - cc.radius + cc.skinWidth + 0.05f;
        RaycastHit hit;
        Vector3 origin = transform.position + cc.center;
        if (Physics.SphereCast(origin, cc.radius * 0.95f, Vector3.down, out hit, castDist, ~0, QueryTriggerInteraction.Ignore))
        {
            bool onSurface = hit.collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit r, castDist + cc.radius * 1.5f);
            Vector3 n = onSurface ? r.normal : hit.normal;
            if (Vector3.Angle(n, Vector3.up) <= maxGroundAngle)
            {
                grounded = true;
                groundNormal = onSurface ? n : Vector3.up;
            }
        }
    }

    void Play(AudioClip c, float vol = 1f)
    {
        if (!c) return;
        if (!sfx)
        {
            if (!warnedMissingSfx) { warnedMissingSfx = true; Debug.LogWarning("SpeedrunController: sfx AudioSource yok.", this); }
            return;
        }
        sfx.PlayOneShot(c, vol);
    }

    void PlayFootstep()
    {
        if (stepClips == null || stepClips.Length == 0 || !sfx) return;

        int index = Random.Range(0, stepClips.Length);
        if (stepClips.Length > 1 && index == lastStepIndex)
            index = (index + 1) % stepClips.Length;

        lastStepIndex = index;
        AudioClip clip = stepClips[index];
        if (!clip) return;

        float prevPitch = sfx.pitch;
        sfx.pitch = Random.Range(0.95f, 1.05f);
        sfx.PlayOneShot(clip, stepVolume);
        sfx.pitch = prevPitch;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float into = Vector3.Dot(vel, hit.normal);
        if (into < 0) vel -= hit.normal * into;
    }

    void StartSlide()
    {
        sliding = true;
        slideAirTimer = slideAirGrace;
        float ready = 1f - Mathf.Clamp01(slideBoostTimer / slideBoostCooldown);
        vel += new Vector3(vel.x, 0, vel.z).normalized * (slideBoost * ready);
        slideBoostTimer = slideBoostCooldown;
        fovKick = Mathf.Max(fovKick, 6f * ready);
        landVel = Mathf.Max(landVel - 0.4f, -8f);
        UpdateSlideSound();
    }

    void SlideMove(Vector3 wishDir, float dt)
    {
        if (grounded) vel += Vector3.ProjectOnPlane(Vector3.down, groundNormal) * (gravity * dt);
        else vel.y -= gravity * dt;

        Vector3 hv = new Vector3(vel.x, 0, vel.z);
        float speed = hv.magnitude;
        if (speed < 0.01f) return;
        bool braking = Vector3.Dot(hv / speed, wishDir) < -0.5f;
        if (groundTime > landGrace) speed = Mathf.Max(speed - slideDecel * (braking ? 3f : 1f) * dt, 0);
        if (!braking && wishDir.sqrMagnitude > 0.01f) hv = Vector3.RotateTowards(hv, wishDir, slideTurn * Mathf.Deg2Rad * dt, 0f);
        hv = hv.normalized * speed;
        vel.x = hv.x;
        vel.z = hv.z;
    }

    void UpdateCrouch(bool crouch, float dt)
    {
        if (!grounded) return;
        float target = crouch ? crouchHeight : standHeight;
        if (!crouch && cc.height < standHeight - 0.01f)
        {
            Vector3 top = transform.position + cc.center + Vector3.up * (cc.height * 0.5f - cc.radius);
            RaycastHit hit;
            if (Physics.SphereCast(top, cc.radius * 0.95f, Vector3.up, out hit, standHeight - cc.height + 0.05f,
                                   ~0, QueryTriggerInteraction.Ignore))
                target = cc.height;
        }
        SetHeight(Mathf.MoveTowards(cc.height, target, dt * 12f));
    }

    void SetHeight(float h)
    {
        cc.height = h;
        cc.center = new Vector3(cc.center.x, feetY + h * 0.5f, cc.center.z);
    }

    void UpdateWallRun(float strafe, float forward, bool jumpHeld)
    {
        Vector3 c = transform.position + cc.center;
        float dist = cc.radius + wallCheckDist;
        RaycastHit hit;
        bool found = wallRunning
            ? WallRay(c, -wallNormal, dist, out hit)
            : (WallRay(c, transform.right, dist, out hit) || WallRay(c, -transform.right, dist, out hit))
              && Vector3.Dot(hit.normal, lastWallNormal) < 0.7f;

        float side = found ? Mathf.Sign(Vector3.Dot(-hit.normal, transform.right)) : 0f;
        bool canRun = found && jumpHeld && HorizontalSpeed > wallRunMinSpeed && forward > 0 && strafe * side >= 0;

        if (wallRunning && !canRun)
        {
            wallRunning = false;
            lastWallNormal = wallNormal;
        }
        else if (canRun)
        {
            if (!wallRunning)
            {
                wallRunning = true;
                vel.y = Mathf.Clamp(vel.y, 1f, 4f);
                fovKick = 4f;
            }
            wallNormal = hit.normal;
            wallSide = side;
            coyoteWallNormal = wallNormal;
            coyoteWallSide = wallSide;
            wallCoyoteTimer = wallCoyoteTime;
        }
    }

    bool WallRay(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
    {
        return Physics.Raycast(from, dir, out hit, dist, wallRunLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.3f;
    }

    void WallRunMove(float dt)
    {
        Vector3 along = Vector3.Cross(wallNormal, Vector3.up).normalized;
        Vector3 h = new Vector3(vel.x, 0, vel.z);
        if (Vector3.Dot(along, h) < 0) along = -along;
        float speed = h.magnitude;
        if (speed < wallRunSpeed) speed = Mathf.Min(speed + wallRunAccel * dt, wallRunSpeed);
        float vy = vel.y - gravity * 0.1f * dt;
        vel = along * speed - wallNormal + Vector3.up * vy;
    }

    void WallJump(Vector3 n, float side)
    {
        if (n.sqrMagnitude < 0.001f) n = -transform.right;

        Vector3 horizVel = new Vector3(vel.x, 0, vel.z);
        Vector3 along = Vector3.ProjectOnPlane(horizVel, n);
        if (along.sqrMagnitude < 0.01f)
            along = Vector3.ProjectOnPlane(transform.forward, n).normalized * wallRunMinSpeed;

        Vector3 lookHoriz = new Vector3(transform.forward.x, 0, transform.forward.z);
        if (lookHoriz.sqrMagnitude < 0.0001f) lookHoriz = along;
        lookHoriz.Normalize();

        Vector3 pushDir = Vector3.Lerp(n, lookHoriz, wallJumpLookAssist).normalized;
        vel = along + along.normalized * wallJumpForward + pushDir * wallJumpOut;
        vel.y = Mathf.Max(vel.y * 0.35f, jumpSpeed);

        lastWallNormal = n;
        wallSide = side;
        wallRunning = false;
        wallCoyoteTimer = 0f;
        wallJumpCdTimer = wallJumpCooldown;
        jumpBufferTimer = coyoteTimer = 0f;
        landVel += jumpKick * 0.7f;
        fovKick = 4.5f;
        Play(jumpClip, 0.8f);
    }

    static bool In(LayerMask m, Collider c) { return ((m.value >> c.gameObject.layer) & 1) != 0; }

    static float Value(ZoneSettings z, float fallback) { return z && z.value != 0 ? z.value : fallback; }

    bool ApplyZones()
    {
        onBoost = false;
        speedLimit = float.MaxValue;
        int mask = jumpLayers | boostLayers | slowLayers | killLayers | checkpointLayers | nextLevelLayers;
        if (mask == 0) return false;

        Vector3 c = transform.position + cc.center;
        Vector3 up = Vector3.up * Mathf.Max(cc.height * 0.5f - cc.radius, 0);
        int n = Physics.OverlapCapsuleNonAlloc(c + up, c - up, cc.radius + zoneReach, zoneHits, mask,
                                               QueryTriggerInteraction.Collide);
        bool onJumpPad = false;
        Collider touchedBoost = null;

        for (int i = 0; i < n; i++)
        {
            Collider h = zoneHits[i];
            ZoneSettings z = h.GetComponentInParent<ZoneSettings>();

            if (In(killLayers, h)) { Respawn(); return true; }

            if (In(nextLevelLayers, h) && !loadingNextLevel)
            {
                loadingNextLevel = true;
                System.Action next = null; // sonraki bölümü yükler; son bölümse null
                string sceneName = z ? z.nextSceneName : null;
                int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
                if (!string.IsNullOrWhiteSpace(sceneName)) next = () => SceneManager.LoadScene(sceneName);
                else if (nextIndex < SceneManager.sceneCountInBuildSettings) next = () => SceneManager.LoadScene(nextIndex);

                if (endPanel)
                {
                    finished = true;
                    running = false; // süre durur
                    if (wind) wind.volume = 0f;
                    StopSlideSound();
                    endPanel.Show(runTime, next);
                }
                else if (next != null) next();
                else Debug.LogWarning("SpeedrunController: NextLevel sahnesi bulunamadı (nextSceneName boş ve build index sonda).");
                return true;
            }

            if (In(checkpointLayers, h) && h != activeCheckpoint)
            {
                activeCheckpoint = h;
                splitTime = runTime;
                Transform sp = z ? z.spawnPoint : null;
                spawnPos = sp ? sp.position : transform.position;
                spawnYaw = sp ? sp.eulerAngles.y : transform.eulerAngles.y;
            }

            // Slow zone sadece zemindeyken ve pad fırlatması aktif değilken hız sınırlar;
            // zıplama pad'lerinin yoğun olduğu kısımda havada hızı kesmez.
            if (In(slowLayers, h) && grounded && launchTimer <= 0f)
                speedLimit = Mathf.Min(speedLimit, Value(z, defaultSlow));

            if (In(jumpLayers, h))
            {
                onJumpPad = true;
                if (h == activeJumpPad) continue;
                activeJumpPad = h;
                vel.y = Value(z, defaultJump);
                launchTimer = 0.15f;
                grounded = sliding = wallRunning = false;
                slideAirTimer = 0f;
                coyoteTimer = jumpBufferTimer = 0;
                fovKick = 8f;
            }

            if (In(boostLayers, h) && launchTimer <= 0f)
            {
                touchedBoost = h;
                Vector3 lookDir = transform.forward;
                lookDir.y = 0;
                if (lookDir.sqrMagnitude < 0.0001f) lookDir = Vector3.forward;
                boostDir = lookDir.normalized;

                if (activeBoostZone != h)
                {
                    activeBoostZone = h;
                    float zoneSpeed = Value(z, defaultBoost);
                    float entrySpeed = HorizontalSpeed;
                    float mult = (z && z.boostMultiplier > 0f) ? z.boostMultiplier : 1f;
                    float extraAboveZone = Mathf.Max(0f, entrySpeed - zoneSpeed) * boostCarryFactor;
                    boostGoalSpeed = (Mathf.Max(zoneSpeed, entrySpeed) + extraAboveZone) * mult;
                }
                onBoost = true;
            }
        }

        if (touchedBoost == null) activeBoostZone = null;
        if (!onJumpPad) activeJumpPad = null;
        return false;
    }

    void ApplyBoostAndSlow(float dt)
    {
        if (onBoost && launchTimer <= 0f && (grounded || boostWorksInAir))
        {
            Vector3 h = new Vector3(vel.x, 0, vel.z);
            float currentSpeed = h.magnitude;
            if (currentSpeed < boostGoalSpeed)
            {
                float nextSpeed = Mathf.MoveTowards(currentSpeed, boostGoalSpeed, boostAccel * dt);
                Vector3 newHoriz = boostDir * nextSpeed;
                vel.x = newHoriz.x;
                vel.z = newHoriz.z;
            }
        }

        // Slow: yalnızca yerde ve fırlatma penceresi dışındayken sınırın üstündeki hızı erit
        if (!grounded || launchTimer > 0f || speedLimit == float.MaxValue) return;

        Vector3 hSlow = new Vector3(vel.x, 0, vel.z);
        float speed = hSlow.magnitude;
        if (speed > speedLimit)
        {
            hSlow *= Mathf.MoveTowards(speed, speedLimit, slowDecel * dt) / speed;
            vel.x = hSlow.x;
            vel.z = hSlow.z;
        }
    }

    public void Respawn()
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0, spawnYaw, 0));
        SetHeight(standHeight);
        cc.enabled = true;
        vel = Vector3.zero;
        pitch = landOffset = landVel = fovKick = lastFallSpeed = launchTimer = slideAirTimer = wallCoyoteTimer = wallJumpCdTimer = 0;
        camClipDist = -1f;
        sliding = wallRunning = false;
        lastWallNormal = coyoteWallNormal = Vector3.zero;
        activeJumpPad = activeBoostZone = null;
        StopSlideSound();
    }

    public void TeleportToEye(Vector3 eye, float yaw, float pitchDeg)
    {
        spawnPos = startPos = eye - Vector3.up * (feetY + standHeight - 0.1f);
        spawnYaw = startYaw = yaw;
        Respawn();
        pitch = Mathf.Clamp(pitchDeg, -89f, 89f);
    }

    void UpdateCamera(float strafe, float dt)
    {
        float hSpeed = HorizontalSpeed;

        bool stepping = ((grounded && !sliding) || wallRunning) && hSpeed > 1f;
        bobWeight = Mathf.Lerp(bobWeight, stepping ? Mathf.Clamp01(hSpeed / maxSpeed) : 0f, dt * 10f);
        bobTimer += dt * Mathf.Min(hSpeed, maxSpeed * 1.5f) * bobStepsPerMeter * Mathf.PI;
        Vector3 bob = new Vector3(Mathf.Cos(bobTimer) * 0.5f, -Mathf.Abs(Mathf.Sin(bobTimer)), 0) * (bobAmount * bobWeight);

        landVel += (-landOffset * 150f - landVel * 15f) * dt;
        landOffset = Mathf.Clamp(landOffset + landVel * dt, -0.3f, 0.25f);

        Vector3 shake = Vector3.zero;
        if (sliding)
        {
            float t = Time.time * 25f;
            float nx = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f;
            shake = new Vector3(nx, ny, 0f) * (slideShake * Mathf.Clamp01(hSpeed / (maxSpeed * 2f)));
        }

        Vector3 eye = new Vector3(cc.center.x, feetY + cc.height - 0.1f, cc.center.z);
        wallPush = Mathf.MoveTowards(wallPush, wallRunning ? 1f : 0f, dt * 6f);
        Vector3 away = transform.InverseTransformDirection(wallNormal) * (wallCamOffset * wallPush);
        Vector3 lp = eye + bob + shake + Vector3.up * landOffset + away;
        lp.y = Mathf.Max(lp.y, feetY + crouchHeight * 0.6f);
        cam.localPosition = lp;

        Vector3 o = transform.position + cc.center;
        Vector3 delta = cam.position - o;
        float desiredDist = delta.magnitude;
        float targetDist = desiredDist;
        if (desiredDist > 0.001f &&
            Physics.SphereCast(o, 0.12f, delta / desiredDist, out RaycastHit ch, desiredDist, ~0, QueryTriggerInteraction.Ignore))
        {
            targetDist = Mathf.Min(desiredDist, ch.distance);
        }
        if (camClipDist < 0f) camClipDist = targetDist;
        else camClipDist = Mathf.Lerp(camClipDist, targetDist, dt * 22f);
        if (desiredDist > 0.001f && camClipDist < desiredDist)
        {
            cam.position = o + (delta / desiredDist) * camClipDist;
        }

        float rollTarget = -strafe * strafeTilt + (sliding ? slideTilt : 0f) + (wallRunning ? wallSide * wallRunTilt : 0f);
        roll = Mathf.Lerp(roll, rollTarget, dt * 8f);
        cam.localRotation = Quaternion.Euler(pitch, 0, roll);

        float speed = vel.magnitude;
        fovKick = Mathf.Lerp(fovKick, 0, dt * 4f);
        float s = Mathf.InverseLerp(maxSpeed, maxSpeed * 3f, speed);
        if (camComp) camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, baseFov + maxFovAdd * s * (2f - s) + fovKick, dt * 6f);

        UpdateWind(speed, dt);
    }

    void UpdateWind(float speed, float dt)
    {
        if (!wind) return;
        if (!wind.clip)
        {
            if (windClip) wind.clip = windClip;
            else
            {
                if (!warnedMissingWindClip) { warnedMissingWindClip = true; Debug.LogWarning("SpeedrunController: wind clip boş.", this); }
                return;
            }
        }

        float denom = Mathf.Max(0.01f, windMaxSpeed - windStartSpeed);
        float t = Mathf.Clamp01((speed - windStartSpeed) / denom);
        float targetVol = t * windMaxVolume;

        wind.volume = Mathf.Lerp(wind.volume, targetVol, dt * 5f);
        wind.pitch = Mathf.Lerp(0.85f, 1.45f, t);

        if (!wind.isPlaying) wind.Play();
    }

    static string Fmt(float t) { return $"{(int)(t / 60)}:{t % 60:00.00}"; }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 22;
        GUI.skin.label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(Screen.width / 2 - 150, 20, 300, 34), Fmt(runTime));
        if (splitTime > 0) GUI.Label(new Rect(Screen.width / 2 - 150, 52, 300, 34), "CP " + Fmt(splitTime));
        GUI.Label(new Rect(Screen.width / 2 - 150, Screen.height - 60, 300, 34),
                  $"{HorizontalSpeed / 0.0254f:0} u/s  ({HorizontalSpeed:0.0} m/s)");
    }
}