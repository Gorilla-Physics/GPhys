// The player's sniper rifle: shoot, eject, pump, change the magazine by hand, look through the scope, and as somebody else's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class HLVRWeaponsLiveFixture
{
    static void Still(string name, Vector3 at, Vector3 lookAt, float fov = 40f)
    {
        var keep = (camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.targetTexture);
        var big = new RenderTexture(1400, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at));
        camera.fieldOfView = fov;
        camera.targetTexture = big;
        camera.Render();
        Save(big, name);
        (camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.targetTexture) = keep;
        big.Release();
    }

    static void Save(RenderTexture from, string name)
    {
        RenderTexture.active = from;
        var t = new Texture2D(from.width, from.height, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
        RenderTexture.active = null;
        Directory.CreateDirectory("SniperStills");
        File.WriteAllBytes("SniperStills/" + name + ".png", t.EncodeToPNG());
        Object.Destroy(t);
    }

    static async Awaitable SniperScene()
    {
        Note("---- sniper rifle");
        RestPose();
        HLVRAmmo.FillAll();
        var target = Box(new Vector3(.22f, 1.3f, 7f), new Vector3(.8f, 1.6f, .3f), new Color(.6f, .2f, .15f));
        target.name = "Target";
        target.AddComponent<FixtureTarget>();
        var gun = Equip<SniperRifle>("SniperRifle_P");
        camera.transform.position = new Vector3(1.5f, 1.7f, .5f);
        look = rightHand;
        await Seconds(.4f);
        Transform Part(string n) => FindDeep(gun.transform, n);
        bool Shown(string n) => Part(n).GetComponent<Renderer>().enabled;
        Expect(Shown("Body") && Shown("Pump") && Shown("Clip") && !Shown("Round") && !Shown("Case"), "rifle shows its body, pump and magazine, and no loose cartridges");
        Expect(gun.GetCurrentAmmo() == 6, $"rifle starts with five and one in the chamber ({gun.GetCurrentAmmo()})");
        Expect(Mathf.Abs(gun.Size / HLVRWeaponBase.ModelScale - .8f) < .001f, "in vr it's 0.8 of its full size");
        Vector3 grip = Part("grip").position;
        Still("right", grip + new Vector3(1.5f, .25f, .45f), grip + new Vector3(0, .05f, .42f));
        Still("left", grip + new Vector3(-1.0f, .35f, -.35f), grip + new Vector3(0, .05f, .3f), 50f);

        label = "sniper fire";
        ShootLibrary.Damage.Clear();
        Vector3 aim = gun.AimForward;
        int shots = ShootLibrary.Shots.Count;
        input.rightControllerIndexFloat = 1f;
        await Step(1);
        input.rightControllerIndexFloat = 0f;
        var round = Object.FindObjectsByType<SniperRound>(FindObjectsSortMode.None).FirstOrDefault();
        await Step(12);
        Expect(ShootLibrary.Shots.Count > shots, "rifle fires");
        var shot = ShootLibrary.Shots.Skip(shots).FirstOrDefault();
        Expect(Vector3.Dot((shot.to - shot.from).normalized, aim) > .999f, "the round goes down the barrel");
        Expect(ShootLibrary.Damage.Count == 1 && ShootLibrary.Damage[0] == "Target 120", "the target takes 120 once: " + string.Join(", ", ShootLibrary.Damage));
        shots = ShootLibrary.Shots.Count;
        await Trigger();
        Expect(ShootLibrary.Shots.Count == shots, "rifle needs a pump before the next shot");

        label = "sniper pump";
        Vector3 boltAt = gun.transform.InverseTransformPoint(Part("bolt").position), pumpAt = gun.transform.InverseTransformPoint(Part("pump").position);
        float boltMoved = 0f, pumpMoved = 0f;
        bool roundSeen = false, filmed = false;
        holdEach = () =>
        {
            boltMoved = Mathf.Max(boltMoved, (gun.transform.InverseTransformPoint(Part("bolt").position) - boltAt).magnitude);
            pumpMoved = Mathf.Max(pumpMoved, (gun.transform.InverseTransformPoint(Part("pump").position) - pumpAt).magnitude);
            roundSeen |= Shown("Round");
            if (gun.RackValue > .9f && !filmed)
            {
                filmed = true;
                grip = Part("grip").position;
                Still("pumped", grip + new Vector3(.75f, .3f, .15f), grip + new Vector3(0, .08f, .12f));
            }
        };
        await RackTest(gun, "sniper pump", pushBack: true);
        holdEach = null;
        Expect(pumpMoved > .055f && boltMoved > .035f && boltMoved < pumpMoved, $"pump slides {pumpMoved * 100f:F1} cm and takes the bolt {boltMoved * 100f:F1} cm with it");
        Expect(roundSeen, "you can see the next round while the bolt is open");
        Expect(Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Count(b => b.name == "SniperCase") == 1, "one empty case comes out");
        Expect(gun.GetCurrentAmmo() == 5, $"five left ({gun.GetCurrentAmmo()})");
        shots = ShootLibrary.Shots.Count;
        await Seconds(.3f);
        await Trigger();
        Expect(ShootLibrary.Shots.Count > shots, "rifle fires after pumping");

        label = "sniper magazine";
        int reserve = HLVRAmmo.Count(HLVRAmmoKind.Sniper);
        input.rightControllerSecondaryButton = true;
        await Step(2);
        input.rightControllerSecondaryButton = false;
        await Step(2);
        Expect(!Shown("Clip"), "the button drops the magazine");
        look = leftHand;
        await Move(leftHand, head.position + new Vector3(-.25f, -.8f, .05f), .5f);
        input.leftGrab = true;
        await Step(2);
        var mag = HLVRHands.HeldItem;
        Expect(mag && mag.kind == HLVRAmmoKind.Sniper && mag.rounds == 5, "the pocket has a full rifle magazine");
        if (mag)
        {
            Still("magazine", leftHand.position + new Vector3(-.3f, .2f, .35f), leftHand.position);
            await Move(leftHand, gun.SocketPosition - (mag.transform.position - leftHand.position), .6f);
            await Step(2);
        }
        input.leftGrab = false;
        await Step(3);
        Expect(Shown("Clip") && HLVRAmmo.Count(HLVRAmmoKind.Sniper) == reserve - 5, "it goes in the left side of the rifle");
        await RackTest(gun, "sniper reload pump", pushBack: true);
        Expect(gun.GetCurrentAmmo() == 5, $"pumping loads the first of the five ({gun.GetCurrentAmmo()})");

        label = "sniper live round";
        reserve = HLVRAmmo.Count(HLVRAmmoKind.Sniper);
        await RackTest(gun, "sniper live round", pushBack: true);
        Expect(HLVRAmmo.Count(HLVRAmmoKind.Sniper) == reserve + 1 && gun.GetCurrentAmmo() == 4, "pumping out a live round puts it back in your pocket");

        await ScopeCheck(gun, "sniper");

        label = "sniper quick reload";
        gun.StartQuickReload();
        await Seconds(3f);
        Expect(gun.GetCurrentAmmo() == 6 && !gun.IsReloading(), $"one press reloads all of it ({gun.GetCurrentAmmo()})");

        label = "sniper remote";
        gun.GetComponent<GPhysHoldable>().isMine = false;
        shots = ShootLibrary.Shots.Count;
        int replays = ShootLibrary.Replays;
        typeof(SniperRifle).GetMethod("PlayNetworkShotEffects", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(gun, null);
        await Seconds(.4f);
        Expect(ShootLibrary.Shots.Count == shots && ShootLibrary.Replays == replays, "somebody else's rifle only makes the noise and the streak here");
        gun.ReplayReloadStep("magout");
        Expect(!Shown("Clip"), "their magazine drops for us as well");

        Unequip(gun);
        Object.Destroy(target);
        await Step(3);
        Expect(!GameObject.Find("SniperLaser") && !GameObject.Find("WeaponScope"), "putting it away cleans up its laser and scope");
    }

    static async Awaitable ScopeScene()
    {
        foreach (string name in new[] { "Crossbow", "SMG" })
        {
            Note("---- " + name + " scope");
            RestPose();
            HLVRWeaponBase gun = name == "SMG" ? Equip<SMG>("SMG_P") : Equip<Crossbow>("Crossbow_P");
            await Seconds(.4f);
            await ScopeCheck(gun, name);
            Unequip(gun);
            await Step(3);
            Expect(!GameObject.Find("WeaponScope"), name + " put away takes its scope with it");
        }
    }

    // the glass from the side, with your eye behind it, and right click on pc.
    static async Awaitable ScopeCheck(HLVRWeaponBase gun, string name)
    {
        label = name + " scope";
        camera.gameObject.tag = "MainCamera";
        look = null;
        Expect(gun.Scope != null, name + " has a scope");
        if (gun.Scope == null) return;
        Transform eye = gun.Scope.Eye;
        Renderer Glass(string n) => (FindDeep(gun.transform, n) ?? FindDeep(gun.transform, "Scope" + n)).GetComponent<Renderer>();
        var target = Box(new Vector3(gun.shootPoint.position.x, gun.shootPoint.position.y, 7.5f), new Vector3(.12f, .12f, .1f), Color.yellow);
        Vector3 cameraWas = camera.transform.position;
        camera.transform.position = eye.position + new Vector3(1f, .2f, 0f);
        await Step(3);
        Expect(!gun.Scope.Showing && !Glass("Reticle").enabled, name + "'s scope is off from the side");
        camera.transform.SetPositionAndRotation(eye.position - gun.AimForward * .13f, Quaternion.LookRotation(gun.AimForward, gun.AimUp));
        await Step(4);
        Expect(gun.Scope.Showing && Glass("Reticle").enabled && Glass("Lens").enabled, name + "'s scope comes on with your eye behind it");
        var scope = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "WeaponScope");
        Expect(scope && scope.enabled, name + "'s scope has a running camera");
        if (scope)
        {
            Vector3 seen = scope.WorldToViewportPoint(target.transform.position);
            Expect(Mathf.Abs(seen.x - .5f) < .02f && Mathf.Abs(seen.y - .5f) < .02f, $"{name}'s crosshair is on what it points at ({seen.x:F3}, {seen.y:F3})");
            scope.Render();
            Save(scope.targetTexture, name + "-picture");
            Still(name + "-scope", camera.transform.position, eye.position + gun.AimForward, 40f);
            Still(name + "-side", eye.position + new Vector3(.35f, .15f, -.35f), eye.position, 40f);
        }
        camera.transform.position = eye.position + new Vector3(1f, .2f, 0f);
        await Step(3);
        Expect(scope && !scope.enabled, name + "'s scope camera stops when you look away");
        HEVSuit.IsDesktop = true;
        DesktopMouse.Attack2 = true;
        await Step(3);
        Expect(gun.Scope.Showing && gun.GetComponent<WeaponScopeView>() is { enabled: true, picture: not null } && !Glass("Reticle").enabled, "right click zooms the " + name + " on pc");
        Expect(WeaponScope.LookScale < 1f, $"and slows looking around ({WeaponScope.LookScale:F2})");
        DesktopMouse.Attack2 = false;
        await Step(3);
        Expect(!gun.Scope.Showing && WeaponScope.LookScale == 1f, "letting go puts it back");
        HEVSuit.IsDesktop = false;
        Object.Destroy(target);
        camera.transform.position = cameraWas;
        look = rightHand;
        await Step(2);
    }
}
