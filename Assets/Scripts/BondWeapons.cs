using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Everything Bond can choose in the menu (WeaponWheel shows them in this order).</summary>
public enum WeaponItem
{
    SleepDart,
    Bullet,
    SilencedBullet,
    SmokeBomb,
    Stone
}

/// <summary>
/// Bond's gun and gadgets. The left mouse button uses the chosen item: sleep darts and silenced bullets are quiet, normal bullets are loud,
/// the silencer breaks after some shots, the smoke bomb hides him, the stone lures soldiers. R fills the magazine again.
/// While he carries a hostage only the smoke bomb and the stone work.
/// The soldiers hear the noise through the AlarmSystem; how far each noise is heard is set there.
/// Put it on the Player. Every reference is assigned in the Inspector.
/// </summary>
public class BondWeapons : MonoBehaviour
{
    [Header("References (Inspector'dan ata)")]
    public PlayerController player;
    [Tooltip("Has Grapple Gun kapalıyken (silahı almadan önce, rehine taşırken) ateş edilemez.")]
    public PlayerInteraction interaction;
    [Tooltip("Main Camera.")]
    public Camera viewCamera;
    public AlarmSystem alarm;
    public WeaponWheel wheel;
    public BondTakedown takedown;
    [Tooltip("Merminin çıktığı nokta: eldeki silahın ucundaki Muzzle objesi.")]
    public Transform muzzle;
    [Tooltip("Mermi izi: Line Renderer'lı bir obje. Boşsa iz görünmez.")]
    public LineRenderer bulletTrail;
    [Tooltip("Boşsa ses çalmaz.")]
    public GameAudio sounds;
    [Tooltip("Silahın Audio Source'u. Boşsa silah sessiz.")]
    public AudioSource gunVoice;
    [Tooltip("Çizgi roman yazıları. Boşsa yazı çıkmaz.")]
    public ComicWords comicWords;
    [Tooltip("Sahnedeki taşlar. Sırayla atılır, bitince ilk atılan geri kullanılır.")]
    public List<ThrownItem> stones = new List<ThrownItem>();
    [Tooltip("Sahnedeki sis bombaları. Aynı anda en fazla bu kadar sis olabilir.")]
    public List<ThrownItem> smokeBombs = new List<ThrownItem>();

    [Header("Gun")]
    [Tooltip("Mermi en fazla kaç metre gider.")]
    public float shootRange = 60f;
    [Tooltip("İki normal mermi arası (saniye).")]
    public float bulletInterval = 0.5f;
    [Tooltip("İki uyutucu mermi arası (saniye).")]
    public float dartInterval = 1.2f;
    [Tooltip("Susturucu toplam kaç atıştan sonra kırılır.")]
    public int silencerShots = 8;
    [Tooltip("Merminin çarpabildiği katmanlar.")]
    public LayerMask hitLayers = ~0;
    [Tooltip("Mermi izinin görünme süresi (saniye).")]
    public float trailTime = 0.06f;
    [Tooltip("Ateşten sonra nişan pozunun sürdüğü süre (saniye).")]
    public float aimPoseTime = 0.6f;

    [Header("Magazines")]
    [Tooltip("Şarjördeki normal mermi. Susturuculu atış da bu şarjörden gider.")]
    public int bulletMagazine = 6;
    [Tooltip("Şarjördeki uyutucu dart.")]
    public int dartMagazine = 6;
    public Key reloadKey = Key.R;
    [Tooltip("Şarjör doldurma süresi (saniye). Yedek mermi sınırsız.")]
    public float reloadTime = 1.5f;

    [Header("Throwing")]
    [Tooltip("Taş ve sis bombası en fazla kaç metreye atılır.")]
    public float throwRange = 20f;
    [Tooltip("Atılan şeyin yatay hızı (metre/saniye).")]
    public float throwSpeed = 14f;
    [Tooltip("İki atış arası (saniye).")]
    public float throwInterval = 0.8f;
    [Tooltip("Elin ayaklardan yüksekliği (metre).")]
    public float handHeight = 1.3f;

    [Header("Recoil (0 = tepme ve sarsıntı yok, 1 = kameradaki tam güç)")]
    [Tooltip("Tepmenin açısı ve sarsıntının gücü: Main Camera > Third Person Camera > Recoil.")]
    public float bulletRecoil = 1f;
    public float silencedRecoil = 0.7f;
    public float dartRecoil = 0.1f;
    [Tooltip("Mermi askere değince ekranın ek sarsıntısı. 1 = Kick Shake'in tamamı.")]
    public float hitShake = 1.4f;
    [Tooltip("Uyutucu dart askere değince ekranın ek sarsıntısı.")]
    public float dartHitShake = 0.1f;
    [Tooltip("Mermi askeri öldürünce ekranın ek sarsıntısı.")]
    public float killShake = 2f;

    [Header("Comic words (boş = kapalı)")]
    public string bulletWord = "BANG!";
    public string silencedWord = "PFFT!";
    public string dartWord = "FWIP!";
    [Tooltip("Mermi askere değince, değdiği yerde.")]
    public string hitWord = "THWACK!";
    [Tooltip("Kafadan vurunca.")]
    public string headshotWord = "HEADSHOT!";
    public string silencerBreaksWord = "CRACK!";
    [Tooltip("Şarjör boşken tetiğe basınca.")]
    public string emptyWord = "CLICK!";

    [Header("Shooting sounds (her mermi türünün ayrı sesi: Clips listesine klip sürükle)")]
    [Tooltip("Normal, susturucusuz ateş.")]
    public SoundSet bulletSounds = new SoundSet();
    [Tooltip("Susturuculu ateş.")]
    public SoundSet silencedSounds = new SoundSet();
    [Tooltip("Uyutucu mermi (dart).")]
    public SoundSet dartSounds = new SoundSet();

    [Header("Reload sound (şarjör doldurma: Clips listesine klip sürükle)")]
    [Tooltip("R'ye basınca çalar. Doldurma Reload Time kadar (1,5 sn) sürer, klip de o uzunlukta olursa iyi oturur.")]
    public SoundSet reloadSounds = new SoundSet();

    [Header("Other sounds (boş bırakılabilir, klip sürükle)")]
    public SoundSet silencerBreakSounds = new SoundSet();
    public SoundSet throwSounds = new SoundSet();
    [Tooltip("Şarjörde mermi ya da dart yokken tetiğe basınca çalar. Şimdiki klip geçici, kendi sesinle değiştir.")]
    public SoundSet emptySounds = new SoundSet();
    [Tooltip("Mermi ya da dart askere değince çalar (Call of Duty'deki isabet sesi).")]
    public SoundSet hitSounds = new SoundSet();

    [Header("State (oyun sırasında izlemek için)")]
    public WeaponItem selected = WeaponItem.SleepDart;
    [Tooltip("Susturucunun kalan atışı. 0 = kırıldı.")]
    public int silencerLeft;
    [Tooltip("Şarjörde kalan normal mermi.")]
    public int bulletsLeft;
    [Tooltip("Şarjörde kalan uyutucu dart.")]
    public int dartsLeft;
    [Tooltip("Açık: şarjör dolduruyor, bu sırada ateş edemez.")]
    public bool isReloading;
    [Tooltip("Açık: az önce ateş etti, nişan pozu oynar.")]
    public bool isShooting;

    private float waitLeft;
    private float aimPoseLeft;
    private float trailLeft;
    private bool isHandFull;
    private WeaponItem itemBeforeCarry;
    private float reloadLeft;
    private WeaponItem reloadingItem;
    private int nextStone;
    private RaycastHit[] hits = new RaycastHit[64];

    private void Awake()
    {
        FillAll();
    }

    private void Start()
    {
        if (bulletTrail != null) bulletTrail.enabled = false;
        if (player == null || interaction == null || viewCamera == null || alarm == null || wheel == null || takedown == null || muzzle == null)
        {
            Debug.LogWarning("BondWeapons: Player, Interaction, View Camera, Alarm, Wheel, Takedown ve Muzzle Inspector'dan atanmalı. Bond ateş edemez.", this);
            enabled = false;
            return;
        }
        if (stones.Count == 0 || stones.Contains(null)) Debug.LogWarning("BondWeapons: Stones listesi boş ya da içinde boş satır var.", this);
        if (smokeBombs.Count == 0 || smokeBombs.Contains(null)) Debug.LogWarning("BondWeapons: Smoke Bombs listesi boş ya da içinde boş satır var.", this);
        if (bulletTrail == null) Debug.LogWarning("BondWeapons: Bullet Trail boş, mermi izi görünmez.", this);
        if (sounds == null || gunVoice == null) Debug.LogWarning("BondWeapons: Sounds ya da Gun Voice boş, silah sessiz.", this);

        string empty = "";
        if (bulletSounds.clips.Count == 0) empty += " Bullet Sounds,";
        if (silencedSounds.clips.Count == 0) empty += " Silenced Sounds,";
        if (dartSounds.clips.Count == 0) empty += " Dart Sounds,";
        if (silencerBreakSounds.clips.Count == 0) empty += " Silencer Break Sounds,";
        if (throwSounds.clips.Count == 0) empty += " Throw Sounds,";
        if (reloadSounds.clips.Count == 0) empty += " Reload Sounds,";
        if (emptySounds.clips.Count == 0) empty += " Empty Sounds,";
        if (hitSounds.clips.Count == 0) empty += " Hit Sounds,";
        if (empty != "") Debug.LogWarning("BondWeapons: şu ses listeleri boş, bunlar çalmaz:" + empty.TrimEnd(','), this);
    }

    // The click on RESUME in the pause menu must not fire the gun.
    private void OnEnable()
    {
        waitLeft = Mathf.Max(waitLeft, 0.1f);
    }

    private void OnDisable()
    {
        isShooting = false;
        if (bulletTrail != null) bulletTrail.enabled = false;
    }

    /// <summary>The mission runs, he has the gun in his hand (or a hostage on his shoulder: then only gadgets), and he is not in the middle of a jump, a pull or a takedown.</summary>
    public bool CanUse()
    {
        if (!isActiveAndEnabled || !alarm.isRunning || takedown.isActive) return false;
        if (!interaction.hasGrappleGun && !player.isCarrying) return false;
        if (interaction.state == InteractionState.Free) return player.canMove;
        return interaction.state == InteractionState.Hidden || interaction.state == InteractionState.Hanging || interaction.state == InteractionState.OnBranch;
    }

    public bool IsAvailable(WeaponItem item)
    {
        if (player.isCarrying && HasMagazine(item)) return false;
        return item != WeaponItem.SilencedBullet || silencerLeft > 0;
    }

    /// <summary>The item is fired out of a magazine; stones and smoke bombs are not.</summary>
    public bool HasMagazine(WeaponItem item)
    {
        return item == WeaponItem.SleepDart || item == WeaponItem.Bullet || item == WeaponItem.SilencedBullet;
    }

    /// <summary>What is left in the magazine of this item. Normal and silenced shots use the same magazine.</summary>
    public int AmmoLeft(WeaponItem item)
    {
        return item == WeaponItem.SleepDart ? dartsLeft : bulletsLeft;
    }

    public int MagazineSize(WeaponItem item)
    {
        return item == WeaponItem.SleepDart ? dartMagazine : bulletMagazine;
    }

    /// <summary>As at the beginning: full magazines, a whole silencer and nothing lying around. MissionManager calls it when the mission starts again.</summary>
    public void ResetWeapons()
    {
        FillAll();
        waitLeft = 0f;
        foreach (ThrownItem stone in stones) if (stone != null) stone.Clear();
        foreach (ThrownItem bomb in smokeBombs) if (bomb != null) bomb.Clear();
    }

    private void Update()
    {
        waitLeft = Mathf.Max(0f, waitLeft - Time.deltaTime);
        aimPoseLeft = Mathf.Max(0f, aimPoseLeft - Time.deltaTime);
        isShooting = aimPoseLeft > 0f;
        trailLeft -= Time.deltaTime;
        if (bulletTrail != null && trailLeft <= 0f) bulletTrail.enabled = false;

        UpdateHand();
        UpdateReload();

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || waitLeft > 0f || isReloading || wheel.isOpen || !CanUse()) return;

        if (selected == WeaponItem.Stone || selected == WeaponItem.SmokeBomb) Throw();
        else if (AmmoLeft(selected) > 0) Shoot();
        else
        {
            Play(emptySounds);
            Say(emptyWord, muzzle.position);
        }
    }

    // A hostage on the shoulder: the gun goes away and a gadget takes its place. After that he has the same gun again.
    private void UpdateHand()
    {
        if (player.isCarrying && HasMagazine(selected))
        {
            isHandFull = true;
            itemBeforeCarry = selected;
            selected = WeaponItem.SmokeBomb;
        }
        else if (!player.isCarrying && isHandFull)
        {
            isHandFull = false;
            selected = itemBeforeCarry;
        }
    }

    // ---------- Magazine ----------

    private void FillAll()
    {
        silencerLeft = silencerShots;
        bulletsLeft = bulletMagazine;
        dartsLeft = dartMagazine;
        isReloading = false;
    }

    private void UpdateReload()
    {
        if (isReloading)
        {
            // Another item in his hand, a jump, a pull or a takedown: the magazine is not filled.
            if (AmmoGroupChanged() || !CanUse())
            {
                isReloading = false;
                return;
            }
            reloadLeft -= Time.deltaTime;
            if (reloadLeft > 0f) return;
            isReloading = false;
            if (reloadingItem == WeaponItem.SleepDart) dartsLeft = dartMagazine;
            else bulletsLeft = bulletMagazine;
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard[reloadKey].wasPressedThisFrame || wheel.isOpen || !CanUse()) return;
        if (!HasMagazine(selected) || AmmoLeft(selected) >= MagazineSize(selected)) return;
        isReloading = true;
        reloadingItem = selected;
        reloadLeft = reloadTime;
        Play(reloadSounds);
    }

    // Putting the silencer on or off keeps the same magazine.
    private bool AmmoGroupChanged()
    {
        return !HasMagazine(selected) || (selected == WeaponItem.SleepDart) != (reloadingItem == WeaponItem.SleepDart);
    }

    // ---------- Gun ----------

    private void Shoot()
    {
        TurnToAim();
        aimPoseLeft = aimPoseTime;
        isShooting = true;
        waitLeft = selected == WeaponItem.SleepDart ? dartInterval : bulletInterval;
        if (selected == WeaponItem.SleepDart) dartsLeft--;
        else bulletsLeft--;

        RaycastHit hit;
        Vector3 end;
        bool touched = Aim(shootRange, out hit, out end);

        if (bulletTrail != null)
        {
            bulletTrail.useWorldSpace = true;
            bulletTrail.positionCount = 2;
            bulletTrail.SetPosition(0, muzzle.position);
            bulletTrail.SetPosition(1, end);
            bulletTrail.enabled = true;
            trailLeft = trailTime;
        }

        EnemyGuard guard = touched ? FindGuard(hit.transform) : null;
        Vector3 bond = player.transform.position;
        Vector3 eye = viewCamera.transform.position;
        Vector3 way = (end - eye).normalized;
        eye += way * Mathf.Max(0f, Vector3.Dot(bond - eye, way)); // soldiers between the camera and Bond do not count
        Ray line = new Ray(eye, way);
        if (guard == null) guard = FindGuardOnLine(line, Vector3.Distance(eye, end));
        if (selected == WeaponItem.SleepDart)
        {
            Play(dartSounds);
            Say(dartWord, muzzle.position);
            Recoil(dartRecoil);
            if (guard != null)
            {
                guard.HitBySleepBullet();
                ShowHit(guard, line, hitWord, dartHitShake);
            }
            alarm.MakeNoise(bond, NoiseType.SleepShot);
            return;
        }

        Recoil(selected == WeaponItem.Bullet ? bulletRecoil : silencedRecoil);
        if (guard != null)
        {
            GuardHitZone zone = guard.HitByBullet(line);
            ShowHit(guard, line, zone == GuardHitZone.Head ? headshotWord : hitWord, guard.state == GuardState.Dead ? killShake : hitShake);
        }
        if (selected == WeaponItem.Bullet)
        {
            Play(bulletSounds);
            Say(bulletWord, muzzle.position);
            alarm.MakeNoise(bond, NoiseType.Shot);
            return;
        }

        Play(silencedSounds);
        Say(silencedWord, muzzle.position);
        alarm.MakeNoise(bond, NoiseType.SilencedShot);
        silencerLeft--;
        if (silencerLeft > 0) return;

        // The last shot was still quiet. From now on the gun is loud.
        Play(silencerBreakSounds);
        Say(silencerBreaksWord, bond + Vector3.up * 1.8f);
        selected = WeaponItem.Bullet;
    }

    // The camera jumps up and shakes a little. The bullet is already away, so it still goes where he aimed.
    private void Recoil(float strength)
    {
        if (wheel.cameraRig != null) wheel.cameraRig.Kick(strength);
    }

    // The X on the crosshair, a harder shake, a word where the bullet hit, and the sound.
    // The sound has its own 2D source, so it does not cut the shot.
    private void ShowHit(EnemyGuard guard, Ray line, string word, float shake)
    {
        wheel.ShowHit(guard.state == GuardState.Dead);
        if (wheel.cameraRig != null) wheel.cameraRig.ShakeShortly(shake);
        float distance = Mathf.Max(0f, Vector3.Dot(guard.transform.position - line.origin, line.direction));
        Say(word, line.GetPoint(distance) + Vector3.up * 0.3f);
        if (sounds != null) sounds.PlayStep(hitSounds, 1f);
    }

    private EnemyGuard FindGuard(Transform part)
    {
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard != null && !guard.IsDown && part.IsChildOf(guard.transform)) return guard;
        }
        return null;
    }

    // An arm or a leg can be outside the soldier's capsule, so the ray flies past him. His hit zones know better.
    private EnemyGuard FindGuardOnLine(Ray line, float distance)
    {
        EnemyGuard nearest = null;
        float best = Mathf.Infinity;
        foreach (EnemyGuard guard in alarm.guards)
        {
            if (guard == null || guard.IsDown || !guard.IsOnLine(line, distance)) continue;
            float away = Vector3.Distance(line.origin, guard.transform.position);
            if (away >= best) continue;
            best = away;
            nearest = guard;
        }
        return nearest;
    }

    // What is in the middle of the screen. Things between the camera and Bond do not count.
    private bool Aim(float range, out RaycastHit hit, out Vector3 end)
    {
        Ray ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 chest = player.transform.position + Vector3.up * handHeight * player.transform.localScale.y;
        Vector3 start = ray.origin + ray.direction * Mathf.Max(0f, Vector3.Dot(chest - ray.origin, ray.direction));
        bool touched = FindFirst(start, ray.direction, range, out hit);
        end = touched ? hit.point : start + ray.direction * range;

        // On foot the bullet leaves from his chest, so a wall right in front of him stops it.
        // Behind a box, on a ledge or in a tree he leans out: there the camera decides.
        if (interaction.state != InteractionState.Free) return touched;
        Vector3 way = end - chest;
        RaycastHit nearer;
        if (!FindFirst(chest, way.normalized, way.magnitude + 0.05f, out nearer)) return touched;
        hit = nearer;
        end = nearer.point;
        return true;
    }

    private bool FindFirst(Vector3 start, Vector3 direction, float range, out RaycastHit first)
    {
        first = default(RaycastHit);
        bool found = false;
        int count = Physics.RaycastNonAlloc(start, direction, hits, range, hitLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(player.transform)) continue;
            if (found && hits[i].distance >= first.distance) continue;
            first = hits[i];
            found = true;
        }
        return found;
    }

    // On foot he turns to where the camera looks. Everywhere else his place decides where he faces.
    private void TurnToAim()
    {
        if (interaction.state != InteractionState.Free) return;
        player.transform.rotation = Quaternion.Euler(0f, viewCamera.transform.eulerAngles.y, 0f);
    }

    // ---------- Gadgets ----------

    private void Throw()
    {
        ThrownItem item = selected == WeaponItem.Stone ? NextStone() : FreeSmokeBomb();
        if (item == null) return;

        TurnToAim();
        waitLeft = throwInterval;
        RaycastHit hit;
        Vector3 goal;
        Aim(throwRange, out hit, out goal);

        // The speed that brings it exactly to the middle of the screen, in an arc.
        Vector3 hand = player.transform.position + Vector3.up * handHeight * player.transform.localScale.y;
        Vector3 way = goal - hand;
        float time = Mathf.Max(0.25f, way.magnitude / Mathf.Max(0.1f, throwSpeed));
        item.Throw(hand, way / time - Physics.gravity * time * 0.5f);
        Play(throwSounds);
    }

    private ThrownItem NextStone()
    {
        if (stones.Count == 0) return null;
        nextStone = (nextStone + 1) % stones.Count;
        return stones[nextStone];
    }

    private ThrownItem FreeSmokeBomb()
    {
        foreach (ThrownItem bomb in smokeBombs)
        {
            if (bomb != null && !bomb.isInUse) return bomb;
        }
        return null;
    }

    // ---------- Helpers ----------

    private void Play(SoundSet set)
    {
        if (sounds != null && gunVoice != null) sounds.PlaySetAt(gunVoice, set, 1f);
    }

    private void Say(string word, Vector3 position)
    {
        if (comicWords != null) comicWords.Show(word, position);
    }
}
