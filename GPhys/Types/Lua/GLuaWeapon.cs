// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using GPhys.Abstracts;
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Lua
{
    public sealed class GLuaWeapon : GWeapon
    {
        internal const string PREFIX = "weapon ";
        static HEVSuit suit;
        static float nextTry;

        internal GLuaBody Lua;
        bool automatic, triggerWas, secondWas, wasHeld;
        float nextShot, nextSecond, reloadEnds;
        Transform model;

        internal bool HasSecondary => Lua != null && Lua.Has("SecondaryAttack");

        public override int GetCurrentAmmo() => maxAmmo > 0 ? currentAmmo : 0;
        public override int GetMaxAmmo() => maxAmmo;
        public override bool IsReloading() => isReloading;

        internal static void HandOut()
        {
            if (Time.unscaledTime < nextTry) return;
            nextTry = Time.unscaledTime + .5f;
            foreach (var addon in GLua.Addons)
            {
                if (!addon.Alive) continue;
                foreach (string key in addon.Entities.Keys.ToArray())
                {
                    if (!key.StartsWith(PREFIX) || GLuaBody.Exists(addon, key)) continue;
                    if (!suit) suit = FindObjectOfType<HEVSuit>();
                    if (!suit || suit.allHoldables == null || !GorillaTagger.Instance || !GWeaponSelect.CanAddItems) return;
                    try { Make(addon, key); }
                    catch (Exception e)
                    {
                        Log.Exception(e, $"making lua {key}");
                        addon.Entities.Remove(key);
                    }
                }
            }
        }

        GLuaAddon addon;

        static void Make(GLuaAddon addon, string key)
        {
            var body = new GameObject(key.Substring(PREFIX.Length));
            var weapon = body.AddComponent<GLuaWeapon>();
            weapon.audioSource = body.AddComponent<AudioSource>();
            weapon.audioSource.playOnAwake = false;
            weapon.shootPoint = new GameObject("muzzle").transform;
            weapon.shootPoint.SetParent(body.transform, false);
            weapon.bulletHolePrefab = Plugin.Instance.BulletHolePrefab;
            weapon.bulletHoleBloodPrefab = Plugin.Instance.BulletHoleBloodPrefab;
            weapon.addon = addon;
            weapon.Configure(addon.Entities[key]);
            weapon.currentAmmo = weapon.maxAmmo;
            weapon.Lua = new GLuaBody(addon, key, body);
            var holdable = weapon.devHoldable = body.AddComponent<GPhysHoldable>();

            var grip = new GameObject("HoldPoint").transform;
            grip.localPosition = new Vector3(.04f, .087f, .05f);
            grip.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            holdable.Setup(new[] { new GPhysHoldable.HoldPoint { point = grip } });
            grip.SetParent(body.transform, true);
            suit.RegisterCustomHoldable(holdable, body.name);
            weapon.Lua.Start();
        }

        internal void Configure(Table about)
        {
            float Number(string key, float otherwise) => (float)(about.Get(key).CastToNumber() ?? otherwise);
            maxAmmo = Mathf.Clamp((int)Number("ClipSize", 0), 0, 9999);
            currentAmmo = Mathf.Min(currentAmmo, maxAmmo);
            damage = Number("Damage", 10);
            fireCooldown = Mathf.Max(.02f, Number("Delay", .2f));
            reloadTime = Mathf.Max(0, Number("ReloadTime", 1.2f));
            maxRange = Mathf.Clamp(Number("Range", 200), 1, 1000);
            automatic = about.Get("Automatic").CastToBool();
            isReloading = false;

            if (model) Destroy(model.gameObject);
            model = new GameObject("model").transform;
            model.SetParent(transform, false);
            var parts = about.Get("Parts");
            float front = .1f, top = .03f;
            void Part(PrimitiveType kind, Vector3 size, Vector3 at, Color color, string picture = null)
            {
                var part = GameObject.CreatePrimitive(kind);
                DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(model, false);
                part.transform.localPosition = at;
                part.transform.localScale = size;
                GLuaBody.Dress(part, color);
                if (picture != null)
                {
                    try { GLuaBody.Wear(part.GetComponent<Renderer>().material, null, (Texture)addon.Assets.Need(picture, typeof(Texture2D), out _)); }
                    catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error); }
                }
                if (at.z + size.z * .5f <= front) return;
                front = at.z + size.z * .5f;
                top = at.y;
            }
            if (parts.Type == DataType.Table)
                foreach (var part in parts.Table.Values)
                {
                    if (part.Type != DataType.Table) continue;
                    if (part.Table.Get("Model").CastToString() is { } wanted)
                    {
                        Vector3 scale = part.Table.Get("Size").UserData?.Object is Vector3 big ? big : Vector3.one * (float)(part.Table.Get("Size").CastToNumber() ?? 1);
                        GameObject shell;
                        try { shell = addon.Assets.Shell(wanted, scale); }
                        catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error); continue; }
                        DestroyImmediate(shell.GetComponent<Collider>());
                        Quaternion turn = part.Table.Get("Turn").UserData?.Object is Quaternion angle ? angle : Quaternion.identity;
                        shell.transform.rotation = turn;
                        float reach = GLuaAssets.BoundsOf(shell).extents.z;
                        shell.transform.SetParent(model, false);
                        Vector3 spot = part.Table.Get("Pos").UserData?.Object is Vector3 there ? there : Vector3.zero;
                        shell.transform.SetLocalPositionAndRotation(spot, turn);
                        if (spot.z + reach > front) { front = spot.z + reach; top = spot.y; }
                        continue;
                    }
                    if (!Enum.TryParse<PrimitiveType>(part.Table.Get("Shape").CastToString() ?? "Cube", true, out var kind)) kind = PrimitiveType.Cube;
                    Part(kind, part.Table.Get("Size").UserData?.Object is Vector3 size ? size : Vector3.one * .05f,
                        part.Table.Get("Pos").UserData?.Object is Vector3 at ? at : Vector3.zero,
                        part.Table.Get("Color").UserData?.Object is Color color ? color : part.Table.Get("Texture").IsNil() ? Color.gray : Color.white, part.Table.Get("Texture").CastToString());
                }
            else
            {
                Color color = about.Get("Color").UserData?.Object is Color given ? given : Color.gray;
                Part(PrimitiveType.Cube, new Vector3(.03f, .1f, .04f), Vector3.zero, color * .6f);
                Part(PrimitiveType.Cube, new Vector3(.035f, .045f, .2f), new Vector3(0, .06f, .06f), color);
            }
            shootPoint.localPosition = new Vector3(0, top, front + .01f);
        }

        void Update()
        {
            bool held = devHoldable && devHoldable.isHeld && devHoldable.isMine && GLua.Allowed;
            if (held && !wasHeld)
            {
                triggerWas = secondWas = true;
                Lua.Call("Deploy");
            }
            wasHeld = held;
            if (!held) return;
            Lua.Call("Think");
            if (isReloading && Time.time >= reloadEnds)
            {
                isReloading = false;
                currentAmmo = maxAmmo;
            }

            bool desktop = HEVSuit.IsDesktop, menu = Plugin.Instance.menuEnabled;
            var pads = ControllerInputPoller.instance;
            bool trigger = !menu && (desktop ? DesktopMouse.Attack : pads && pads.rightControllerIndexFloat > .5f);
            bool second = !menu && (desktop ? DesktopMouse.Attack2 : pads && pads.leftControllerIndexFloat > .5f);
            bool reload = !menu && (desktop ? DesktopMouse.Active && Keyboard.current?.rKey.wasPressedThisFrame == true : pads && pads.rightControllerPrimaryButton);
            if (trigger && (automatic || !triggerWas)) Shoot(false);
            if (second && !secondWas) Second();
            if (reload) StartReload();
            triggerWas = trigger;
            secondWas = second;
        }

        void OnDisable()
        {
            if (wasHeld) Lua?.Call("Holster");
            wasHeld = isReloading = false;
        }

        public override void Shoot(bool leftHand)
        {
            if (Time.time < nextShot || isReloading) return;
            nextShot = Time.time + fireCooldown;
            if (maxAmmo > 0 && currentAmmo <= 0)
            {
                StartReload();
                return;
            }
            lastShotTime = Time.time;
            Lua.Call("PrimaryAttack");
        }

        void Second()
        {
            if (Time.time < nextSecond || !HasSecondary) return;
            nextSecond = Time.time + fireCooldown;
            Lua.Call("SecondaryAttack");
        }

        public override void StartReload()
        {
            if (isReloading || maxAmmo <= 0 || currentAmmo >= maxAmmo) return;
            isReloading = true;
            reloadEnds = Time.time + reloadTime;
            Lua.Call("Reload");
        }

        public override void DoRecoil(Transform hand) { }

        internal void SetAmmo(double rounds) => currentAmmo = Mathf.Clamp(double.IsNaN(rounds) ? 0 : (int)Math.Min(rounds, maxAmmo), 0, maxAmmo);

        internal Vector3 Aim => DesktopMouse.AimFrom(shootPoint.position, shootPoint.forward, maxRange);

        internal DynValue Fire(Script script, float hurt, float spread, int count)
        {
            Vector3 from = shootPoint.position, aim = Aim;
            var rig = GorillaTagger.Instance.offlineVRRig;
            var last = DynValue.Nil;
            for (int i = 0; i < Mathf.Clamp(count, 1, 32); i++)
            {
                Vector3 way = spread > 0 ? Quaternion.LookRotation(aim) * (Quaternion.Euler(UnityEngine.Random.insideUnitCircle * Mathf.Min(spread, 45)) * Vector3.forward) : aim;
                last = GLuaLibrary.UtilLibrary.Trace(script, from, from + way * maxRange, out var hit, gameObject, GorillaTagger.Instance.gameObject,
                    GorillaLocomotion.GTPlayer.Instance.gameObject, rig ? rig.gameObject : null);
                if (!hit.collider) continue;
                if (hit.collider.GetComponentInParent<GNPC>() is { } npc && npc)
                {
                    npc.TakeDamage(hurt, GTHealth.DamageType.Bullet, hit.point, hit.normal);
                    npc.OnBleedEffect(hit.point);
                    continue;
                }
                if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForceAtPosition(way * hurt * .2f, hit.point, ForceMode.Impulse);
                float usual = damage;
                damage = hurt;
                ProcessHit(hit);
                damage = usual;
            }
            return last;
        }

        void OnDestroy()
        {
            Lua?.Call("OnRemove");
            Lua?.Forget();
            if (suit && devHoldable) suit.UnregisterCustomHoldable(devHoldable);
        }
    }
}
