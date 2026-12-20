using UnityEngine;

// Source / Quake tarzı FPS hareketi: bhop, air strafe, surf, slide + kamera hissi.
// Kurulum: Player objesine CharacterController + bu script. Kamera "cam"a (yoksa otomatik bulunur ve Player'a bağlanır).
// Player'ın scale'i 1,1,1 olmalı. Legacy Input kullanır (Active Input Handling: "Both").
[RequireComponent(typeof(CharacterController))]
public class SpeedrunController : MonoBehaviour
{
    public Transform cam;
    public float sensitivity = 2f;

    [Header("Hareket (metre/sn) - parantezde CS:S karşılığı")]
    public float maxSpeed = 7f;        // sv_maxspeed 250u ≈ 6.35 m/s
    public float groundAccel = 10f;    // sv_accelerate 10
    public float airAccel = 12f;       // sv_airaccelerate: bhop 12, surf sunucuları 100-150
    public float airSpeedCap = 0.8f;   // 30u ≈ 0.76 m/s. Air strafe ile hız kazanmanın sırrı bu
    public float friction = 5f;        // sv_friction 4-5.2
    public float stopSpeed = 2.5f;     // sv_stopspeed 100u
    public float gravity = 20f;        // sv_gravity 800u ≈ 20.3 m/s²
    public float jumpSpeed = 7.5f;     // ~57u zıplama yüksekliği
    public bool autoBhop = true;       // tuşu basılı tut = her inişte zıpla
    public float maxGroundAngle = 45f; // bundan dik yüzey = zemin değil = surf rampası

    [Header("Zıplama hissi")]
    public float jumpBuffer = 0.12f;   // yere değmeden az önce basılan zıplamayı hatırla
    public float coyoteTime = 0.1f;    // kenardan çıktıktan kısa süre sonra da zıplayabil

    [Header("Slide (Ctrl veya C)")]
    public float slideStartSpeed = 5f; // bundan yavaşsan slide yerine çömelirsin
    public float slideBoost = 4f;      // slide başlarken verilen ani hız
    public float slideBoostCooldown = 1f;
    public float slideFriction = 0.6f; // slide'da sürtünme (normal: friction)
    public float slideEndSpeed = 3f;
    public float slideSteer = 2f;      // slide'da A/D ile yön değiştirme gücü
    public float crouchHeight = 1f;
    public float crouchSpeed = 3.5f;

    [Header("Kamera hissi")]
    public float baseFov = 75f;        // Unity FOV dikeydir: 75 dikey ≈ 106 yatay (16:9)
    public float maxFovAdd = 20f;      // maxSpeed*3 hızda eklenen FOV
    public float strafeTilt = 2f;      // A/D'ye basınca kamera yatışı (derece)
    public float slideTilt = 4f;
    public float bobAmount = 0.05f;
    public float bobStepsPerMeter = 0.45f;
    public float landDip = 0.15f;      // iniş çökmesi, düşüş hızıyla ölçeklenir
    public float slideShake = 0.015f;
    public AudioSource wind;           // opsiyonel: loop'lu rüzgar sesi, hızlandıkça açılır

    CharacterController cc;
    Camera camComp;
    Vector3 vel;
    Vector3 groundNormal = Vector3.up;
    bool grounded, wasGrounded, sliding;
    float pitch, roll, standHeight, bottomY;
    float jumpBufferTimer, coyoteTimer, boostTimer, lastFallSpeed;
    float bobTimer, bobWeight, landOffset, landVel, fovKick;

    public Vector3 Velocity => vel;
    public float HorizontalSpeed => new Vector3(vel.x, 0, vel.z).magnitude;
    public bool IsSliding => sliding;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.slopeLimit = maxGroundAngle;
        standHeight = cc.height;
        bottomY = cc.center.y - cc.height * 0.5f; // çömelirken ayaklar yerinde kalsın
        Cursor.lockState = CursorLockMode.Locked;

        if (!cam) cam = GetComponentInChildren<Camera>()?.transform ?? Camera.main?.transform;
        if (!cam) Debug.LogError("SpeedrunController: kamera bulunamadı, 'cam' alanına kamerayı sürükle.", this);
        else
        {
            if (!cam.IsChildOf(transform)) cam.SetParent(transform, false); // ayrı kamera karakteri takip etmez
            camComp = cam.GetComponent<Camera>();
            if (camComp) camComp.fieldOfView = baseFov;
        }
        if (GetComponent<Rigidbody>()) Debug.LogWarning("SpeedrunController: Rigidbody'yi kaldır, CharacterController ile çakışır.", this);
    }

    void Update()
    {
        // shortcut: fizik değişken dt ile Update'te; sonuçlar FPS'e göre çok az değişir.
        // Rekabetçi leaderboard olacaksa sabit tick'e (örn. 100Hz + kamera interpolasyonu) geç.
        float dt = Time.deltaTime;

        transform.Rotate(0, Input.GetAxisRaw("Mouse X") * sensitivity, 0);
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -89f, 89f);

        bool crouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        jumpBufferTimer = Input.GetButtonDown("Jump") ? jumpBuffer : jumpBufferTimer - dt;
        bool jump = (autoBhop && Input.GetButton("Jump")) || jumpBufferTimer > 0;

        float strafe = Input.GetAxisRaw("Horizontal");
        Vector3 wish = transform.right * strafe + transform.forward * Input.GetAxisRaw("Vertical");
        bool crouched = cc.height < standHeight - 0.05f;
        float wishSpeed = Mathf.Min(wish.magnitude, 1f) * (crouched && !sliding ? crouchSpeed : maxSpeed);
        wish.Normalize();

        wasGrounded = grounded;
        CheckGround();
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - dt;
        boostTimer -= dt;
        if (grounded && !wasGrounded) OnLand();

        // Havada Ctrl tutup hızlı inersen de slide başlar (bhop -> slide akışı).
        if (grounded && crouchHeld && !sliding && HorizontalSpeed > slideStartSpeed) StartSlide();
        if (sliding && (!crouchHeld || !grounded || HorizontalSpeed < slideEndSpeed)) sliding = false;

        if (jump && coyoteTimer > 0)
        {
            // Zıplanan karede sürtünme yok: bhop'ta hız kaybolmamasının sebebi bu. Slide-jump momentumu korur.
            vel.y = jumpSpeed;
            grounded = sliding = false;
            coyoteTimer = jumpBufferTimer = 0;
        }

        if (grounded)
        {
            if (sliding)
            {
                ApplyFriction(slideFriction, dt);
                vel += Vector3.ProjectOnPlane(Vector3.down, groundNormal) * gravity * dt; // yokuş aşağı hızlan
                Accelerate(wish, wishSpeed, wishSpeed, slideSteer, dt);
            }
            else
            {
                ApplyFriction(friction, dt);
                Accelerate(wish, wishSpeed, wishSpeed, groundAccel, dt);
            }
            vel = Vector3.ProjectOnPlane(vel, groundNormal); // rampada yüzeye yapış
        }
        else
        {
            vel.y -= gravity * dt;
            // Hedef hız cap'lenir ama ivme kapanmamış wishSpeed ile ölçeklenir (Source PM_AirAccelerate).
            // Sonuç: düz W havada hız kazandırmaz, mouse ile birlikte A/D strafe kazandırır.
            Accelerate(wish, Mathf.Min(wishSpeed, airSpeedCap), wishSpeed, airAccel, dt);
            lastFallSpeed = -vel.y;
        }

        cc.Move(vel * dt); // çarpışmalar OnControllerColliderHit'te hızı keser
        UpdateCrouch(crouchHeld || sliding, dt);
        UpdateCamera(strafe, dt);
    }

    void StartSlide()
    {
        sliding = true;
        if (boostTimer > 0) return; // boost spam'i engelle, slide yine olur
        vel += new Vector3(vel.x, 0, vel.z).normalized * slideBoost;
        boostTimer = slideBoostCooldown;
        fovKick = 6f;
        landVel -= 0.4f;
    }

    void OnLand()
    {
        // Küçük hoplarda çökme yok, yüksekten düşünce kamera yaylanır.
        landVel -= Mathf.Max(lastFallSpeed - 4f, 0) * landDip;
    }

    void Accelerate(Vector3 dir, float targetSpeed, float scaleSpeed, float accel, float dt)
    {
        float add = targetSpeed - Vector3.Dot(vel, dir); // sadece o yöndeki hız izdüşümüne bakar
        if (add <= 0) return;
        vel += Mathf.Min(accel * scaleSpeed * dt, add) * dir;
    }

    void ApplyFriction(float f, float dt)
    {
        float speed = vel.magnitude;
        if (speed < 0.001f) { vel = Vector3.zero; return; }
        float drop = Mathf.Max(speed, stopSpeed) * f * dt;
        vel *= Mathf.Max(speed - drop, 0) / speed;
    }

    void CheckGround()
    {
        grounded = false;
        groundNormal = Vector3.up;
        if (vel.y > jumpSpeed * 0.5f) return; // yükselirken (rampadan fırlarken) zemine yapışma

        float castDist = cc.height * 0.5f - cc.radius + cc.skinWidth + 0.05f;
        Vector3 center = transform.position + cc.center;
        if (Physics.SphereCast(center, cc.radius * 0.95f, Vector3.down, out RaycastHit hit,
                               castDist, ~0, QueryTriggerInteraction.Ignore)
            && Vector3.Angle(hit.normal, Vector3.up) <= maxGroundAngle)
        {
            grounded = true;
            groundNormal = hit.normal;
        }
    }

    void UpdateCrouch(bool crouch, float dt)
    {
        float target = crouch ? crouchHeight : standHeight;
        if (!crouch && cc.height < standHeight - 0.01f)
        {
            // Kafanın üstü doluysa (tünel altı) kalkma.
            Vector3 top = transform.position + cc.center + Vector3.up * (cc.height * 0.5f - cc.radius);
            if (Physics.SphereCast(top, cc.radius * 0.95f, Vector3.up, out _, standHeight - cc.height + 0.05f,
                                   ~0, QueryTriggerInteraction.Ignore))
                target = cc.height;
        }
        cc.height = Mathf.MoveTowards(cc.height, target, dt * 8f);
        cc.center = new Vector3(cc.center.x, bottomY + cc.height * 0.5f, cc.center.z);
    }

    void UpdateCamera(float strafe, float dt)
    {
        if (!cam) return;
        float hSpeed = HorizontalSpeed;
        float totalSpeed = vel.magnitude; // düşerken de hızlı hissettirsin

        // Head bob: sadece yerde koşarken, adım hızına bağlı.
        float bobTarget = grounded && !sliding && hSpeed > 1f ? Mathf.Clamp01(hSpeed / maxSpeed) : 0f;
        bobWeight = Mathf.Lerp(bobWeight, bobTarget, dt * 10f);
        bobTimer += dt * Mathf.Min(hSpeed, maxSpeed * 1.5f) * bobStepsPerMeter;
        float step = bobTimer * Mathf.PI;
        Vector3 bob = new Vector3(Mathf.Cos(step) * 0.5f, -Mathf.Abs(Mathf.Sin(step)), 0) * (bobAmount * bobWeight);

        // İniş yayı.
        landVel += (-landOffset * 150f - landVel * 15f) * dt;
        landOffset += landVel * dt;

        // Slide titremesi.
        Vector3 shake = Vector3.zero;
        if (sliding)
        {
            float t = Time.time * 25f;
            shake = new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0)
                  * (slideShake * 2f * Mathf.Clamp01(hSpeed / (maxSpeed * 2f)));
        }

        Vector3 eye = new Vector3(cc.center.x, bottomY + cc.height - 0.1f, cc.center.z);
        cam.localPosition = eye + bob + shake + Vector3.up * landOffset;

        // Yatış: strafe yönüne hafif, slide'da daha fazla.
        roll = Mathf.Lerp(roll, -strafe * strafeTilt + (sliding ? slideTilt : 0f), dt * 8f);
        cam.localRotation = Quaternion.Euler(pitch, 0, roll);

        // FOV: hızlandıkça açılır (ease-out), slide başında kısa bir tekme.
        fovKick = Mathf.Lerp(fovKick, 0, dt * 4f);
        float s = Mathf.InverseLerp(maxSpeed, maxSpeed * 3f, totalSpeed);
        if (camComp)
            camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, baseFov + maxFovAdd * s * (2f - s) + fovKick, dt * 6f);

        if (wind)
        {
            float w = Mathf.InverseLerp(maxSpeed * 0.8f, maxSpeed * 3f, totalSpeed);
            wind.volume = Mathf.Lerp(wind.volume, w, dt * 4f);
            wind.pitch = 0.8f + w * 0.6f;
        }
    }

    // Surf'ün kalbi: dik rampaya çarpınca hızın yüzeye doğru olan kısmını sil (Source ClipVelocity, overbounce 1).
    // Hız yok olmaz, rampa boyunca kayar; yerçekimi + rampaya doğru strafe = surf.
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float into = Vector3.Dot(vel, hit.normal);
        if (into < 0) vel -= hit.normal * into;
    }

    void OnGUI()
    {
        GUI.Label(new Rect(Screen.width / 2 - 80, Screen.height - 60, 300, 30),
                  $"{HorizontalSpeed / 0.0254f:0} u/s  ({HorizontalSpeed:0.0} m/s)  {(sliding ? "SLIDE" : grounded ? "ZEMİN" : "HAVA")}"); // 1 Source birimi ≈ 2.54 cm
    }
}
