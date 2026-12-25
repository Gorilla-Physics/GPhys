using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// throws the real ball at walls, npcs, props and the player, then films one frame of the shockring.
public class CombineBallFixture : MonoBehaviour
{
    const string Key = "CombineBallFixture";
    readonly List<GameObject> scene = new();
    int passed;

    public static void Begin()
    {
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        new GameObject(Key).AddComponent<CombineBallFixture>();
    };

    static void Finish(string message, int code)
    {
        File.WriteAllText("result.txt", message);
        EditorApplication.Exit(code);
    }

    void Start()
    {
        Application.logMessageReceived += (text, trace, type) =>
        {
            if (type == LogType.Exception) Finish("FAIL " + text + "\n" + trace, 1);
        };
        StartCoroutine(Run());
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    GameObject Box(Vector3 at, Vector3 size)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.position = at;
        box.transform.localScale = size;
        scene.Add(box);
        return box;
    }

    T Npc<T>(Vector3 at, string side = "Zombie", float health = 50f) where T : GNPC
    {
        var npc = Box(at, new Vector3(.6f, 1.8f, .6f)).AddComponent<T>();
        npc.NpcClass = side;
        npc.maxHealth = health;
        return npc;
    }

    CombineBall Throw(Vector3 at, Vector3 way, GNPC owner = null, bool cosmetic = false)
    {
        var body = new GameObject("ball");
        body.transform.position = at;
        body.AddComponent<SphereCollider>().radius = .209f;
        body.AddComponent<Rigidbody>();
        var ball = body.AddComponent<CombineBall>();
        if (cosmetic) ball.StartCosmetic(way * CombineBall.LaunchSpeed);
        else
        {
            ball.lifetime = 2f;
            ball.Launch(way, CombineBall.LaunchSpeed);
        }
        if (owner) ball.SetNpcOwner(owner);
        scene.Add(body);
        return ball;
    }

    void Clear()
    {
        foreach (var thing in scene) if (thing) DestroyImmediate(thing);
        scene.Clear();
        ExplosionLibrary.Instance.Booms.Clear();
        GTHealth.Instance.Taken = 0f;
        passed++;
    }

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    IEnumerator Run()
    {
        const float Speed = CombineBall.LaunchSpeed;
        yield return null;

        // between two walls it keeps its speed and stays on its line, then dies of old age.
        Box(new Vector3(5f, 0f, 0f), new Vector3(1f, 6f, 6f));
        Box(new Vector3(-5f, 0f, 0f), new Vector3(1f, 6f, 6f));
        var ball = Throw(Vector3.zero, Vector3.right);
        int turns = 0;
        float side = 1f, born = Time.time;
        while (ball && ExplosionLibrary.Instance.Booms.Count == 0)
        {
            yield return new WaitForFixedUpdate();
            if (!ball || ball.rb.isKinematic) break;
            Vector3 v = ball.rb.velocity;
            Require(Mathf.Abs(v.magnitude - Speed) < .2f, $"The ball went {v.magnitude:0.##} m/s instead of {Speed}.");
            Require(Mathf.Abs(ball.transform.position.y) < .3f && Mathf.Abs(ball.transform.position.x) < 4.7f, $"The ball left its line at {ball.transform.position}.");
            if (Mathf.Sign(v.x) != side) { side = -side; turns++; }
        }
        Require(turns >= 3, $"The ball only bounced {turns} times.");
        Require(Mathf.Abs(Time.time - born - 2f) < .15f, $"The ball lasted {Time.time - born:0.##}s instead of 2.");
        Require(ExplosionLibrary.Instance.Booms.Count == 1, "The ball should go off once.");
        Clear();

        // 45 degrees in, 45 degrees out.
        Box(Vector3.down * .5f, new Vector3(20f, 1f, 20f));
        ball = Throw(new Vector3(-2f, 2.2f, 0f), new Vector3(1f, -1f, 0f).normalized);
        yield return Steps(12);
        Require(Vector3.Angle(ball.rb.velocity, new Vector3(1f, 1f, 0f)) < 2f, $"A slanted bounce came off as {ball.rb.velocity}.");
        Clear();

        // straight through everybody in the line.
        var victims = new[] { Npc<GNPC>(Vector3.right * 2f), Npc<GNPC>(Vector3.right * 4f), Npc<GNPC>(Vector3.right * 6f) };
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(25);
        foreach (var victim in victims) Require(victim.IsDead && victim.fizzleWhenDead, "The ball did not dissolve the whole line.");
        Require(Vector3.Angle(ball.rb.velocity, Vector3.right) < 1f, "Killing somebody turned the ball.");
        Clear();

        // after a kill, the next bounce goes for the nearest one left.
        Npc<GNPC>(Vector3.right * 2f);
        var hiding = Npc<GNPC>(new Vector3(1f, 0f, 4f));
        Box(new Vector3(5f, 0f, 0f), new Vector3(1f, 6f, 6f));
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(35);
        Require(hiding.IsDead, "The ball did not seek after its first kill.");
        Clear();

        // no kill yet, so a target that far off the line is left alone.
        hiding = Npc<GNPC>(new Vector3(1f, 0f, 4f));
        Box(new Vector3(5f, 0f, 0f), new Vector3(1f, 6f, 6f));
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(30);
        Require(!hiding.IsDead, "The ball seeked before it had killed anything.");
        Clear();

        var friend = Npc<GNPC>(Vector3.right * 2f, "Friendly");
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(12);
        Require(!friend.IsDead && ball.rb.velocity.x < 0f, "The ball should bounce off a friend.");
        Clear();

        var strider = Npc<Strider>(Vector3.right * 2f, "Combine", 350f);
        Throw(Vector3.zero, Vector3.right);
        yield return Steps(12);
        Require(strider.Taken == 0f && ExplosionLibrary.Instance.Booms.Count == 1, "The ball should burst on a strider.");
        Clear();

        var hunter = Npc<Hunter>(Vector3.right * 2f, "Combine", 210f);
        Throw(Vector3.zero, Vector3.right);
        yield return Steps(12);
        Require(hunter.IsDead && ExplosionLibrary.Instance.Booms.Count == 1, "A hunter should dissolve and burst the ball.");
        Clear();

        // a light prop gets pushed along.
        var prop = Box(Vector3.right * 2f, Vector3.one * .5f).AddComponent<Rigidbody>();
        prop.useGravity = false;
        prop.mass = 5f;
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(15);
        Require(prop.linearVelocity.x > 5f && ball.rb.velocity.x > 0f, $"The prop was not knocked away ({prop.linearVelocity}).");
        Clear();

        // yours goes through you, a soldier's costs 15.
        var body = new GameObject("player");
        body.transform.position = Vector3.right * 2f;
        var player = GTPlayer.Instance = body.AddComponent<GTPlayer>();
        player.headCollider = body.AddComponent<SphereCollider>();
        ball = Throw(Vector3.zero, Vector3.right);
        yield return Steps(15);
        Require(GTHealth.Instance.Taken == 0f && ball.transform.position.x > 3f, "Your own ball should pass through you.");
        Clear();
        var soldier = Npc<GNPC>(Vector3.left * 3f, "Combine");
        ball = Throw(Vector3.zero, Vector3.right, soldier);
        yield return Steps(12);
        Require(GTHealth.Instance.Taken == 15f && ball.rb.velocity.x < 0f, $"A soldier's ball did {GTHealth.Instance.Taken} damage.");
        Destroy(body);
        Clear();

        Box(new Vector3(3f, 0f, 0f), new Vector3(1f, 6f, 6f));
        ball = Throw(Vector3.zero, Vector3.right, cosmetic: true);
        yield return Steps(15);
        Require(ball.transform.position.x < 1.5f, "The cosmetic ball did not bounce.");
        Clear();

        yield return Ring();
        Finish($"PASS {passed} combine ball cases", 0);
    }

    IEnumerator Ring()
    {
        var shader = Shader.Find("Legacy Shaders/Particles/Additive");
        var rig = new GameObject("rig");
        foreach (var name in new[] { "spark", "combinemuzzle1_nocull", "combinemuzzle2_nocull" })
        {
            var part = new GameObject(name);
            part.transform.SetParent(rig.transform);
            part.AddComponent<MeshRenderer>().sharedMaterial = new Material(shader);
        }
        var sprite = new Texture2D(2, 2);
        sprite.LoadImage(File.ReadAllBytes("lgtning.png"));
        rig.SetActive(false);
        HL2FXLibrary.LoadMaterials(rig, sprite);

        var view = Camera.main ? Camera.main : new GameObject("cam") { tag = "MainCamera" }.AddComponent<Camera>();
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.black;
        view.transform.SetPositionAndRotation(new Vector3(0f, 7f, -16f), Quaternion.Euler(22f, 0f, 0f));
        var target = new RenderTexture(960, 540, 24);
        view.targetTexture = target;
        yield return null;
        HL2FXLibrary.Instance.CombineBallExplosion(Vector3.up);
        float start = Time.time;
        while (Time.time - start < .1f) yield return null;
        yield return null;
        view.Render();
        RenderTexture.active = target;
        var shot = new Texture2D(960, 540);
        shot.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        shot.Apply();
        File.WriteAllBytes("ring.png", shot.EncodeToPNG());
        var made = HL2FXLibrary.Instance.transform.Find("HL2FX lgtning");
        Require(made, "The ring never made its material.");
        Require(made.GetComponent<MeshFilter>().sharedMesh.vertexCount > 100, "The shockring has no geometry.");
        passed++;
    }
}
