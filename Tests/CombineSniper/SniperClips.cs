// The sandbox Combine Sniper: his pose and rifle, the laser, the shot, and that only a bang or a fire next to him kills him.
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class CombineSoldierFixture
{
    static CombineSniper SpawnSniper(Vector3 at, float yaw)
    {
        var go = new GameObject("CombineSniper_P(Clone)");
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        return Track(go).AddComponent<CombineSniper>();
    }

    static async Task SniperClips()
    {
        using var clip = new Clip("sniper");
        Vector3 cam = new Vector3(2.2f, 1.3f, 2.0f), look = new Vector3(0, .75f, .35f);

        // dropped half a metre up, the way the menu spawns him, looking down +z with nobody around.
        PlacePlayer(new Vector3(0, 0, -30f), 0f);
        var sniper = SpawnSniper(new Vector3(0, .5f, 0), 0f);
        for (int i = 0; i < 60 && !sniper.Muzzle; i++) await Awaitable.NextFrameAsync();
        Require(sniper.Muzzle, "sniper: no body or no rifle.");
        for (int i = 0; i < 24; i++) await clip.Shot(cam, look, "nobody there", null, i == 20 ? "sniper-side" : null);
        await clip.Shot(new Vector3(-1.6f, 1.2f, 1.9f), look, null, null, "sniper-left");
        await clip.Shot(new Vector3(.05f, 1.35f, 3.2f), new Vector3(0, .8f, 0), null, null, "sniper-front");
        Vector3 home = sniper.transform.position;
        Require(Mathf.Abs(home.y) < .03f, "sniper: isn't standing on the floor, " + home.y);
        Require(sniper.Muzzle.position.y is > .4f and < 1.4f, "sniper: rifle is at " + sniper.Muzzle.position.y);
        float level = Vector3.Angle(sniper.Muzzle.forward, Vector3.forward);
        Done.Add($"sniper pose: muzzle {sniper.Muzzle.position:F2}, barrel {level:F0} degrees off where he looks");
        Require(level < 20f, $"sniper: the rifle points {level:F0} degrees away from where he looks.");
        Require(!sniper.Aiming && sniper.ShotsFired == 0, "sniper: aimed at nobody.");

        // behind him doesn't count, in front does.
        Require(!sniper.Enemy, "sniper: saw the player behind him.");
        PlacePlayer(new Vector3(1.5f, 0, 14f), 180f);
        GTHealth.Instance.currentHealth = 100f;
        int aimed = 0;
        float barrel = 180f;
        for (int i = 0; i < 80 && sniper.ShotsFired == 0; i++)
        {
            await clip.Shot(cam, look, "laser on the player", null, aimed == 12 ? "sniper-aim" : null);
            if (!sniper.Aiming) continue;
            aimed++;
            barrel = Vector3.Angle(sniper.Muzzle.forward, sniper.Cursor - sniper.Muzzle.position);
            Require(GameObject.Find("SniperLaser"), "sniper: no laser while aiming.");
        }
        Require(sniper.ShotsFired == 1 && aimed is >= 18 and <= 24, $"sniper: {sniper.ShotsFired} shots after aiming for {aimed / 20f:F2}s, it should be one after 1s.");
        Require(barrel < 8f, $"sniper: the rifle is {barrel:F0} degrees off the laser when he fires.");
        for (int i = 0; i < 10; i++) await clip.Shot(cam, look, "shot");
        Require(Mathf.Approximately(GTHealth.Instance.currentHealth, 80f), "sniper: the player should have 80 health left, not " + GTHealth.Instance.currentHealth + ". " +
            string.Join(" | ", ShootLibrary.Instance.Shots.Select(s => $"{s.start:F2} to {s.end:F2} by {s.owner}")) + ", rounds still flying: " + Object.FindObjectsByType<SniperRound>(FindObjectsSortMode.None).Length +
            ", straight ahead: " + string.Join(", ", Physics.RaycastAll(sniper.Muzzle.position, sniper.Cursor - sniper.Muzzle.position, 60f).Select(h => $"{h.collider.name} {h.distance:F1}")));
        Require(!sniper.Aiming, "sniper: aims while he reloads.");
        for (int i = 0; i < 60 && sniper.ShotsFired == 1; i++) await clip.Shot(cam, look, "and again");
        Require(sniper.ShotsFired == 2, "sniper: never shot again.");
        Done.Add($"sniper shot: {aimed / 20f:F2}s of laser, {barrel:F1} degrees between barrel and laser, 20 damage, reloads and fires again");

        // a wall in the way.
        for (int i = 0; i < 12; i++) await clip.Shot(cam, look, "wall");
        var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        wall.transform.position = new Vector3(0, 2f, 8f);
        wall.transform.localScale = new Vector3(12f, 4f, 1f);
        Physics.SyncTransforms();
        float health = GTHealth.Instance.currentHealth;
        for (int i = 0; i < 70; i++) await clip.Shot(cam, look, "wall");
        Require(GTHealth.Instance.currentHealth >= health, "sniper: shot the player through a metre of wall.");
        Object.Destroy(wall);
        PlacePlayer(new Vector3(0, 0, -30f), 0f);

        // other npcs.
        var zombie = Track(new GameObject("Zombie target")).AddComponent<Zombie>();
        zombie.transform.position = new Vector3(-1f, 0, 10f);
        var body = zombie.gameObject.AddComponent<CapsuleCollider>();
        body.height = 1.4f; body.radius = .3f; body.center = Vector3.up * .7f;
        var mate = SpawnSoldier(new Vector3(3f, 0, 7f), 0f, CombineSoldier.WeaponType.Smg1);
        Thinkers.Clear();
        int before = sniper.ShotsFired;
        for (int i = 0; i < 120 && zombie && !zombie.IsDead; i++) await clip.Shot(cam, look, "zombie");
        Require(!zombie || zombie.IsDead, "sniper: the zombie's still alive after " + (sniper.ShotsFired - before) + " shots.");
        Require(mate && !mate.IsDead && mate.CurrentHealth >= mate.MaxHealth, "sniper: hurt his own side.");
        Done.Add("sniper targets: blocked by a wall, kills a zombie, leaves a Combine Soldier alone");

        // he doesn't move, whatever you do to him.
        Require((sniper.transform.position - home).magnitude < .05f, "sniper: wandered off to " + sniper.transform.position);
        var types = new[] { GTHealth.DamageType.Normal, GTHealth.DamageType.Bullet, GTHealth.DamageType.Slash, GTHealth.DamageType.Crush, GTHealth.DamageType.Shock };
        foreach (var type in types) sniper.TakeDamage(1000f, type, sniper.EyePosition(), Vector3.forward, "test");
        sniper.TakeDamage(1000f);
        sniper.TakeDamage(1000f, "test");
        Require(!sniper.IsDead, "sniper: died to something that isn't a bang or a fire.");
        ExplosionLibrary.LastBlast = (home + Vector3.forward * 5f, Time.frameCount);
        sniper.TakeDamage(1000f, GTHealth.DamageType.Blast);
        Require(!sniper.IsDead, "sniper: a bang five metres away killed him.");
        ExplosionLibrary.LastBlast = (home + Vector3.forward, Time.frameCount);
        sniper.TakeDamage(5f, GTHealth.DamageType.Blast);
        Require(!sniper.IsDead, "sniper: a bang too weak to kill him killed him.");
        sniper.TakeDamage(60f, GTHealth.DamageType.Blast);
        Require(sniper.IsDead, "sniper: survived a grenade at his feet.");
        for (int i = 0; i < 30; i++) await clip.Shot(cam, look, "grenade", null, i == 20 ? "sniper-dead" : null);
        Require(!GameObject.Find("SniperLaser"), "sniper: his laser outlived him.");

        var second = SpawnSniper(Vector3.zero, 0f);
        for (int i = 0; i < 60 && !second.Muzzle; i++) await Awaitable.NextFrameAsync();
        second.TakeDamage(1f, GTHealth.DamageType.Burn);
        Require(second.IsDead, "sniper: fire didn't kill him.");
        Done.Add("sniper damage: bullets, fists and far or weak blasts do nothing, a close blast or any fire kills");
        await Cut();
    }
}
