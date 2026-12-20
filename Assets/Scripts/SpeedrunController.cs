using UnityEngine;

// Source tarzı FPS hareketi (bhop, air strafe, surf) + slide, wall run, zone'lar ve kamera hissi.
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
    public float airAccel = 14f;       // sv_airaccelerate: bhop 12, surf 100-150
    public float airSpeedCap = 1.1f;   // 30u: air strafe ile hız kazanmanın sırrı
    public float friction = 6f;
    public float stopSpeed = 3.5f;
    public float gravity = 28f;
    public float jumpSpeed = 9f;
    public bool autoBhop = true;       // tuşu basılı tut = her inişte zıpla
    public float maxGroundAngle = 45f; // daha dik yüzey = surf rampası
    public float jumpBuffer = 0.12f;   // yere değmeden az önce basılan zıplamayı hatırla
    public float coyoteTime = 0.1f;    // kenardan çıktıktan kısa süre sonra da zıplayabil

    [Header("Slide (Ctrl / C)")]
    public float slideStartSpeed = 7f;
    public float slideBoost = 6f;
    public float slideBoostCooldown = 1f;
    public float slideFriction = 0.6f;
    public float slideEndSpeed = 4f;
    public float slideSteer = 2f;
    public float crouchHeight = 1f;
    public float crouchSpeed = 5f;

    [Header("Wall run")]
    public float wallRunMinSpeed = 7f;
    public float wallRunSpeed = 13f;     // W ile bu hıza kadar hızlanır, üstündeysen hız korunur
    public float wallRunAccel = 10f;
    public float wallJumpOut = 6f;      // duvardan uzağa itiş
    public float wallJumpForward = 4f;  // koşu yönünde ek hız: duvarın ötesine uçarsın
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
    public float defaultJump = 18f;    // fırlatma hızı (m/s)
    public float defaultBoost = 28f;   // boost hedef hızı (m/s)
    public float boostAccel = 70f;     // boost hedefe ne hızlı çeker (m/s²)
    public float defaultSlow = 3f;     // slow hız sınırı (m/s)
    public float slowDecel = 30f;      // sınırın üstündeki hız ne hızlı erir (m/s²)
    public float zoneReach = 0.15f;    // zone'a bu kadar yakınken de değmiş sayılır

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
    public AudioSource sfx;            // opsiyonel: zıplama/iniş/slide sesleri buradan çalar
    public AudioClip jumpClip, landClip, slideClip;
    public float jumpKick = 0.5f;      // zıplarken kameranın yukarı sıçraması

    CharacterController cc;
    Camera camComp;
    Vector3 vel, groundNormal = Vector3.up;
    bool grounded, sliding, wallRunning;
    float pitch, roll, standHeight, feetY;
    float jumpBufferTimer, coyoteTimer, slideBoostTimer, launchTimer, lastFallSpeed;

    Vector3 wallNormal, lastWallNormal;
    float wallSide;

    readonly Collider[] zoneHits = new Collider[16];
    Collider activeJumpPad, activeCheckpoint;
    Vector3 spawnPos;
    float spawnYaw;
    bool onBoost;
    Vector3 boostDir;
    float boostTarget, boostStartSpeed;
    float speedLimit; // slow zone sınırı, yoksa float.MaxValue

    float runTime, splitTime;
    bool running;
    Vector3 startPos;
    float startYaw;

    float wallPush;
    float bobTimer, bobWeight, landOffset, landVel, fovKick;

    float HorizontalSpeed => new Vector3(vel.x, 0, vel.z).magnitude;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.slopeLimit = maxGroundAngle;
        if (wallRunLayers == 0) wallRunLayers = LayerMask.GetMask("WallRun");
        standHeight = cc.height;
        feetY = cc.center.y - cc.height * 0.5f; // çömelirken ayaklar yerinde kalsın
        spawnPos = startPos = transform.position; // ilk checkpoint = başlangıç
        spawnYaw = startYaw = transform.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;

        if (!cam) cam = GetComponentInChildren<Camera>()?.transform ?? Camera.main?.transform;
        if (!cam) { Debug.LogError("SpeedrunController: kamera yok, 'cam' alanına sürükle.", this); enabled = false; return; }
        if (!cam.IsChildOf(transform)) cam.SetParent(transform, false); // ayrı kamera karakteri takip etmez
        camComp = cam.GetComponent<Camera>();
        if (camComp) { camComp.fieldOfView = baseFov; camComp.nearClipPlane = 0.05f; } // duvara yapışınca near clip kesmesin
    }

    void Update()
    {
        // shortcut: fizik değişken dt ile Update'te, sonuç FPS'e göre çok az değişir. Leaderboard olacaksa sabit tick'e geç.
        float dt = Mathf.Min(Time.deltaTime, 0.033f); // takılma karesinde dev adım atıp duvardan/zeminden geçme
        if (Input.GetKeyDown(KeyCode.R)) // R = baştan başla: süre sıfırlanır, checkpoint silinir
        {
            spawnPos = startPos; spawnYaw = startYaw; activeCheckpoint = null;
            runTime = splitTime = 0; running = false;
            Respawn();
            return;
        }

        // Girdi
        transform.Rotate(0, Input.GetAxisRaw("Mouse X") * sensitivity, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -89f, 89f);
        float strafe = Input.GetAxisRaw("Horizontal");
        float forward = Input.GetAxisRaw("Vertical");
        if (!running && (strafe != 0 || forward != 0 || Input.GetButtonDown("Jump"))) running = true; // ilk harekette başlar
        if (running) runTime += dt;
        bool crouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        jumpBufferTimer = Input.GetButtonDown("Jump") ? jumpBuffer : jumpBufferTimer - dt;
        bool jump = jumpBufferTimer > 0 || (autoBhop && Input.GetButton("Jump"));

        // Durum
        launchTimer -= dt;
        slideBoostTimer -= dt;
        bool wasGrounded = grounded;
        CheckGround();
        if (ApplyZones()) return; // öldü, checkpoint'e ışınlandı
        if (grounded && !wasGrounded) // küçük hoplarda çökme/ses yok
        {
            float fall = Mathf.Max(lastFallSpeed - 4f, 0);
            landVel -= fall * landDip;
            if (fall > 0) Play(landClip, Mathf.Clamp01(fall / 10f));
        }
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - dt;

        if (grounded && crouchHeld && !sliding && HorizontalSpeed > slideStartSpeed) StartSlide();
        if (sliding && (!crouchHeld || !grounded || HorizontalSpeed < slideEndSpeed)) sliding = false;

        if (grounded) { wallRunning = false; lastWallNormal = Vector3.zero; }
        else UpdateWallRun(strafe, forward);

        if (wallRunning && jumpBufferTimer > 0) WallJump(); // duvarda basılı tutmak değil, basmak gerekir
        else if (jump && coyoteTimer > 0)
        {
            vel.y = jumpSpeed; // zıplanan karede sürtünme yok: bhop'ta hız bu yüzden korunur
            landVel += jumpKick;
            fovKick = Mathf.Max(fovKick, 2f);
            Play(jumpClip, 0.6f);
            grounded = sliding = false;
            coyoteTimer = jumpBufferTimer = 0;
        }

        // Hareket
        Vector3 wishDir = transform.right * strafe + transform.forward * forward;
        bool crouched = cc.height < standHeight - 0.05f;
        float wishSpeed = Mathf.Min(wishDir.magnitude, 1f) * (crouched && !sliding ? crouchSpeed : maxSpeed);
        wishSpeed = Mathf.Min(wishSpeed, speedLimit); // slow zone: kendi ivmenle sınırı geçemezsin
        wishDir.Normalize();

        if (grounded)
        {
            ApplyFriction(sliding ? slideFriction : friction, dt);
            if (sliding) vel += Vector3.ProjectOnPlane(Vector3.down, groundNormal) * (gravity * dt); // yokuş aşağı hızlan
            Accelerate(wishDir, wishSpeed, wishSpeed, sliding ? slideSteer : groundAccel, dt);
            vel = Vector3.ProjectOnPlane(vel, groundNormal); // rampada yüzeye yapış
        }
        else if (wallRunning) WallRunMove(dt);
        else
        {
            vel.y -= gravity * dt;
            // Hedef hız cap'lenir ama ivme cap'siz wishSpeed ile ölçeklenir (Source PM_AirAccelerate):
            // düz W havada hız kazandırmaz, mouse ile A/D strafe kazandırır.
            Accelerate(wishDir, Mathf.Min(wishSpeed, airSpeedCap), wishSpeed, airAccel, dt);
            lastFallSpeed = -vel.y;
        }

        ApplyBoostAndSlow(dt);
        cc.Move(vel * dt); // çarpışmalar OnControllerColliderHit'te hızı keser
        UpdateCrouch(crouchHeld || sliding, dt);
        UpdateCamera(strafe, dt);
    }

    // --- Temel hareket ---

    void Accelerate(Vector3 dir, float targetSpeed, float scaleSpeed, float accel, float dt)
    {
        float add = targetSpeed - Vector3.Dot(vel, dir); // sadece o yöndeki hıza bakar
        if (add > 0) vel += Mathf.Min(accel * scaleSpeed * dt, add) * dir;
    }

    void ApplyFriction(float f, float dt)
    {
        float speed = vel.magnitude;
        if (speed < 0.001f) { vel = Vector3.zero; return; }
        vel *= Mathf.Max(speed - Mathf.Max(speed, stopSpeed) * f * dt, 0) / speed;
    }

    void CheckGround()
    {
        grounded = false;
        groundNormal = Vector3.up;
        if (launchTimer > 0 || vel.y > jumpSpeed * 0.5f) return; // fırlatılırken/yükselirken zemine yapışma

        float castDist = cc.height * 0.5f - cc.radius + cc.skinWidth + 0.05f;
        RaycastHit hit;
        Vector3 origin = transform.position + cc.center;
        if (Physics.SphereCast(origin, cc.radius * 0.95f, Vector3.down, out hit, castDist, ~0, QueryTriggerInteraction.Ignore))
        {
            // SphereCast kenar/birleşim yerinde yamuk normal verir; hızlıyken ProjectOnPlane bunu rastgele yukarı
            // fırlatmaya çevirir (zıplayınca "alakasız yere uçma"). Düz aşağı ray gerçek yüzey normalini verir.
            bool onSurface = hit.collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit r, castDist + cc.radius * 1.5f);
            Vector3 n = onSurface ? r.normal : hit.normal;
            if (Vector3.Angle(n, Vector3.up) <= maxGroundAngle)
            {
                grounded = true;
                groundNormal = onSurface ? n : Vector3.up; // kenarda ray kaçtıysa düz say
            }
        }
    }

    void Play(AudioClip c, float vol = 1f) { if (sfx && c) sfx.PlayOneShot(c, vol); }

    // Surf'ün kalbi: yüzeye doğru olan hızı sil (Source ClipVelocity). Hız rampa boyunca kayarak korunur.
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float into = Vector3.Dot(vel, hit.normal);
        if (into < 0) vel -= hit.normal * into;
    }

    // --- Slide / çömelme ---

    void StartSlide()
    {
        sliding = true;
        Play(slideClip);
        if (slideBoostTimer > 0) return; // boost spam'i yok, slide yine olur
        vel += new Vector3(vel.x, 0, vel.z).normalized * slideBoost;
        slideBoostTimer = slideBoostCooldown;
        fovKick = 6f;
        landVel -= 0.4f;
    }

    void UpdateCrouch(bool crouch, float dt)
    {
        float target = crouch ? crouchHeight : standHeight;
        if (!crouch && cc.height < standHeight - 0.01f)
        {
            Vector3 top = transform.position + cc.center + Vector3.up * (cc.height * 0.5f - cc.radius);
            RaycastHit hit;
            if (Physics.SphereCast(top, cc.radius * 0.95f, Vector3.up, out hit, standHeight - cc.height + 0.05f,
                                   ~0, QueryTriggerInteraction.Ignore))
                target = cc.height; // kafanın üstü dolu, kalkma
        }
        SetHeight(Mathf.MoveTowards(cc.height, target, dt * 8f));
    }

    void SetHeight(float h)
    {
        cc.height = h;
        cc.center = new Vector3(cc.center.x, feetY + h * 0.5f, cc.center.z);
    }

    // --- Wall run ---

    void UpdateWallRun(float strafe, float forward)
    {
        Vector3 c = transform.position + cc.center;
        float dist = cc.radius + wallCheckDist;
        RaycastHit hit;
        bool found = wallRunning
            ? WallRay(c, -wallNormal, dist, out hit) // koşarken duvarı normalinden takip et: bakış serbest, kavisli duvar çalışır
            : (WallRay(c, transform.right, dist, out hit) || WallRay(c, -transform.right, dist, out hit))
              && Vector3.Dot(hit.normal, lastWallNormal) < 0.7f; // aynı duvara geri yapışma, karşı duvara olur

        float side = Mathf.Sign(Vector3.Dot(-hit.normal, transform.right)); // +1: duvar sağda
        bool canRun = found && HorizontalSpeed > wallRunMinSpeed && forward > 0 && strafe * side >= 0; // duvardan uzağa strafe = bırak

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
                vel.y = Mathf.Clamp(vel.y, 1f, 4f); // düşüşü kes, hafif yukarı kavisle başla
                fovKick = 4f;
            }
            wallNormal = hit.normal;
            wallSide = side;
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
        float vy = vel.y - gravity * 0.1f * dt; // hafif yerçekimi: süre sınırı yok, duvarda istediğin kadar kal
        vel = along * speed - wallNormal + Vector3.up * vy; // -wallNormal: dış kavisli duvarda temas kopmasın
    }

    void WallJump()
    {
        // Titanfall tarzı: duvara giden hızı at, koşu yönünü koru + biraz hızlan + duvardan uzağa it
        Vector3 along = Vector3.ProjectOnPlane(new Vector3(vel.x, 0, vel.z), wallNormal);
        vel = along + along.normalized * wallJumpForward + wallNormal * wallJumpOut;
        vel.y = jumpSpeed;
        lastWallNormal = wallNormal;
        wallRunning = false;
        jumpBufferTimer = coyoteTimer = 0;
        fovKick = 3f;
    }

    // --- Zone'lar ---

    static bool In(LayerMask m, Collider c) { return ((m.value >> c.gameObject.layer) & 1) != 0; }

    static float Value(ZoneSettings z, float fallback) { return z && z.value != 0 ? z.value : fallback; }

    // Kapsülü hafif şişirip zone collider'larıyla çakıştırır: üstünde durma, yandan değme ve trigger'lar tek yoldan.
    // true = oyuncu öldü.
    bool ApplyZones()
    {
        onBoost = false;
        speedLimit = float.MaxValue;
        int mask = jumpLayers | boostLayers | slowLayers | killLayers | checkpointLayers;
        if (mask == 0) return false;

        Vector3 c = transform.position + cc.center;
        Vector3 up = Vector3.up * Mathf.Max(cc.height * 0.5f - cc.radius, 0);
        int n = Physics.OverlapCapsuleNonAlloc(c + up, c - up, cc.radius + zoneReach, zoneHits, mask,
                                               QueryTriggerInteraction.Collide);
        bool onJumpPad = false;
        for (int i = 0; i < n; i++)
        {
            Collider h = zoneHits[i];
            ZoneSettings z = h.GetComponentInParent<ZoneSettings>();

            if (In(killLayers, h)) { Respawn(); return true; }

            if (In(checkpointLayers, h) && h != activeCheckpoint)
            {
                activeCheckpoint = h;
                splitTime = runTime;
                Transform sp = z ? z.spawnPoint : null;
                spawnPos = sp ? sp.position : transform.position;
                spawnYaw = sp ? sp.eulerAngles.y : transform.eulerAngles.y;
            }

            if (In(slowLayers, h)) speedLimit = Mathf.Min(speedLimit, Value(z, defaultSlow)); // çakışırsa en düşük sınır

            if (In(boostLayers, h))
            {
                Vector3 d = z && !z.usePadDirection ? vel : (z ? z.transform : h.transform).forward;
                d.y = 0;
                if (d.sqrMagnitude < 0.25f) d = transform.forward; // duruyorsan bakış yönü
                onBoost = true;
                boostDir = d.normalized;
                boostTarget = Value(z, defaultBoost);
                boostStartSpeed = Vector3.Dot(vel, boostDir); // sürtünmeden önceki hız, bkz. ApplyBoostAndSlow
            }

            if (In(jumpLayers, h))
            {
                onJumpPad = true;
                if (h == activeJumpPad) continue; // üstünde dururken tekrar tetikleme, çıkıp girince tetiklenir
                activeJumpPad = h;
                vel.y = Value(z, defaultJump);
                launchTimer = 0.15f; // zemine yapışma, yoksa kısa fırlatmalar yutulur
                grounded = sliding = wallRunning = false;
                coyoteTimer = jumpBufferTimer = 0;
                fovKick = 8f;
            }
        }
        if (!onJumpPad) activeJumpPad = null;
        return false;
    }

    void ApplyBoostAndSlow(float dt)
    {
        // Boost: pad yönündeki hızı hedefe çeker. Bu karenin sürtünmesinden önceki hızdan başlar ki sürtünme
        // hedefe ulaşmayı engellemesin; hedefin üstündeysen dokunmaz.
        // Sadece yerde: havada sürtünme yok, pad yönü strafe'le karışıp oyuncuyu yana savurur.
        if (onBoost && grounded && boostStartSpeed < boostTarget)
        {
            float want = Mathf.MoveTowards(boostStartSpeed, boostTarget, boostAccel * dt);
            float cur = Vector3.Dot(vel, boostDir);
            if (want > cur) vel += boostDir * (want - cur);
        }

        // Slow: sınırın üstündeki hızı (bhop/boost'tan gelen) yumuşakça erit. Kendi ivmen zaten wishSpeed'de sınırlı.
        Vector3 h = new Vector3(vel.x, 0, vel.z);
        float speed = h.magnitude;
        if (speed > speedLimit)
        {
            h *= Mathf.MoveTowards(speed, speedLimit, slowDecel * dt) / speed;
            vel.x = h.x;
            vel.z = h.z;
        }
    }

    public void Respawn()
    {
        cc.enabled = false; // CharacterController açıkken ışınlama yoksayılır
        transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0, spawnYaw, 0));
        SetHeight(standHeight);
        cc.enabled = true;
        vel = Vector3.zero;
        pitch = landOffset = landVel = fovKick = lastFallSpeed = launchTimer = 0;
        sliding = wallRunning = false;
        lastWallNormal = Vector3.zero;
        activeJumpPad = null;
    }

    // Editör "Play From Scene Camera" için: göz bu noktaya, bakış bu yöne gelecek şekilde başlat. R de buraya döner.
    public void TeleportToEye(Vector3 eye, float yaw, float pitchDeg)
    {
        spawnPos = startPos = eye - Vector3.up * (feetY + standHeight - 0.1f); // UpdateCamera'daki göz yüksekliği
        spawnYaw = startYaw = yaw;
        Respawn();
        pitch = Mathf.Clamp(pitchDeg, -89f, 89f);
    }

    // --- Kamera ---

    void UpdateCamera(float strafe, float dt)
    {
        float hSpeed = HorizontalSpeed;

        // Head bob: yerde koşarken ve wall run'da, adım hızına bağlı.
        bool stepping = ((grounded && !sliding) || wallRunning) && hSpeed > 1f;
        bobWeight = Mathf.Lerp(bobWeight, stepping ? Mathf.Clamp01(hSpeed / maxSpeed) : 0f, dt * 10f);
        bobTimer += dt * Mathf.Min(hSpeed, maxSpeed * 1.5f) * bobStepsPerMeter * Mathf.PI;
        Vector3 bob = new Vector3(Mathf.Cos(bobTimer) * 0.5f, -Mathf.Abs(Mathf.Sin(bobTimer)), 0) * (bobAmount * bobWeight);

        // İniş yayı
        landVel += (-landOffset * 150f - landVel * 15f) * dt;
        landOffset += landVel * dt;

        // Slide titremesi
        Vector3 shake = Vector3.zero;
        if (sliding)
        {
            float t = Time.time * 25f;
            shake = new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0)
                  * (slideShake * 2f * Mathf.Clamp01(hSpeed / (maxSpeed * 2f)));
        }

        Vector3 eye = new Vector3(cc.center.x, feetY + cc.height - 0.1f, cc.center.z);
        wallPush = Mathf.MoveTowards(wallPush, wallRunning ? 1f : 0f, dt * 6f);
        Vector3 away = transform.InverseTransformDirection(wallNormal) * (wallCamOffset * wallPush);
        cam.localPosition = eye + bob + shake + Vector3.up * landOffset + away;

        // Kamera hiçbir zaman geometrinin içine girmesin: gövde merkezinden kameraya küre at, çarparsa önünde dur.
        Vector3 o = transform.position + cc.center, d = cam.position - o;
        RaycastHit ch;
        if (Physics.SphereCast(o, 0.12f, d.normalized, out ch, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            cam.position = o + d.normalized * ch.distance;

        // Yatış: strafe'e hafif, slide'da fazla, wall run'da duvardan uzağa.
        float rollTarget = -strafe * strafeTilt + (sliding ? slideTilt : 0f) + (wallRunning ? wallSide * wallRunTilt : 0f);
        roll = Mathf.Lerp(roll, rollTarget, dt * 8f);
        cam.localRotation = Quaternion.Euler(pitch, 0, roll);

        // FOV: hızla açılır (ease-out) + kısa tekmeler. Toplam hız: düşerken de hızlı hissettirsin.
        float speed = vel.magnitude;
        fovKick = Mathf.Lerp(fovKick, 0, dt * 4f);
        float s = Mathf.InverseLerp(maxSpeed, maxSpeed * 3f, speed);
        if (camComp) camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, baseFov + maxFovAdd * s * (2f - s) + fovKick, dt * 6f);

        if (wind)
        {
            float w = Mathf.InverseLerp(maxSpeed * 0.8f, maxSpeed * 3f, speed);
            wind.volume = Mathf.Lerp(wind.volume, w, dt * 4f);
            wind.pitch = 0.8f + w * 0.6f;
        }
    }

    static string Fmt(float t) { return $"{(int)(t / 60)}:{t % 60:00.00}"; }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 22;
        GUI.skin.label.alignment = TextAnchor.UpperCenter;
        GUI.Label(new Rect(Screen.width / 2 - 150, 20, 300, 34), Fmt(runTime));
        if (splitTime > 0) GUI.Label(new Rect(Screen.width / 2 - 150, 52, 300, 34), "CP " + Fmt(splitTime));
        GUI.Label(new Rect(Screen.width / 2 - 150, Screen.height - 60, 300, 34),
                  $"{HorizontalSpeed / 0.0254f:0} u/s  ({HorizontalSpeed:0.0} m/s)"); // 1 Source birimi ≈ 2.54 cm
    }
}
