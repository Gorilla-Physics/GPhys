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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class MonsterFivePlayerVideo
{
    [Serializable] private sealed class EventData { public string[] Fields; }
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly string[] Names = { "Quinn", "Casey", "Robin", "Riley", "Sasha" };
    private static readonly Color[] Colors = { new(.28f, .60f, .85f), new(.87f, .52f, .18f), new(.28f, .72f, .46f),
        new(.68f, .37f, .82f), new(.9f, .73f, .23f) };

    internal static void Run(Func<GameModeManager> create, Action<GameModeManager> tick,
        Action<Camera, string, int, int> capture)
    {
        using var link = new MonsterNetworkRegression.LoopbackLink();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var players = Names.Select((_, index) => new NetPlayer { UserId = "player" + (index + 1) }).ToArray();
        NetworkSystem.Instance.AllNetPlayers = players;
        NetworkSystem.Instance.LocalPlayer = players[0];
        var manager = create();
        var mode = manager.Modes.Select(entry => entry.Mode).OfType<BeTheMonster>().Single();
        manager.Select(mode);
        manager.HostMatch();
        SendState();
        var lobby = Latest();
        for (int i = 1; i < players.Length; i++) Deliver(players[i], "ready", "");
        SendState();
        Require(Read().Phase == BeTheMonster.Phase.Voting, "The five-player lobby never started voting.");
        mode.Vote(0);
        for (int i = 1; i < players.Length; i++) Event(players[i], "vote", "0");
        SendState();
        var elected = Read();
        Require(elected.Phase == BeTheMonster.Phase.ChooseMonster && elected.Map == 0 &&
            elected.Members.Count == 5, "The five participants did not agree on their arena and monster.");

        var arena = new MonsterFacilityArena();
        MonsterNetworkRegression.Prepare(arena, scene);
        SendState();
        Require(MapManager.Instance.CurrentMap is MonsterFacilityArena, "Facility was not loaded for the chosen round.");

        var bundle = AssetBundle.LoadFromFile(File.ReadAllText("bundle-path.txt").Trim());
        Require(bundle, "The installed GPhys bundle could not be opened.");
        GameObject prefab = bundle.LoadAsset<GameObject>("PitDrone_P");
        Require(prefab, "The installed GPhys bundle has no PitDrone_P.");
        Vector3 spawn = new(0f, 0f, 11f);
        Quaternion facing = Quaternion.Euler(0f, 180f, 0f);
        var pitModel = Object.Instantiate(prefab, spawn, facing);
        pitModel.name = "Pit Drone";
        foreach (var body in pitModel.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
        foreach (var collider in pitModel.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        var materials = new Dictionary<Material, Material>();
        var pitTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/BundledAssets/GPhys/Models/betterpitdrone/pit_drone_01.bmp");
        Require(pitTexture, "The Pit Drone skin was not imported into the video fixture.");
        foreach (var renderer in pitModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            renderer.updateWhenOffscreen = true;
            renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
            {
                if (!source) return null;
                if (materials.TryGetValue(source, out var material)) return material;
                material = MaterialOf(new Color(.78f, .64f, .50f));
                material.mainTexture = source.HasProperty("_Base_Texture") ? source.GetTexture("_Base_Texture") ?? pitTexture : pitTexture;
                if (material.mainTexture) material.color = Color.white;
                materials.Add(source, material);
                return material;
            }).ToArray();
        }
        var animator = pitModel.GetComponentInChildren<Animator>(true);
        if (animator)
        {
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Update(0f);
        }
        pitModel.AddComponent<GNPC>();
        var owner = new GameObject("Pit Drone owner").AddComponent<GNPC>();
        var monster = players.Single(player => player.UserId == elected.Monster);
        int monsterIndex = Array.IndexOf(players, monster);
        var survivors = players.Where(player => player != monster).ToArray();
        string id = PhysNetworking.EnsureSpawnId(owner.gameObject);
        PhysNetworking.SpawnedObjectAndIDs.Remove(owner.gameObject);
        PhysNetworking.SpawnedObjectAndIDs[pitModel] = id;
        var ownership = PhysNetworking.SetObjectOwnership(pitModel, false);
        ownership.OwnerId = monster.UserId;
        ownership.MonsterMatchObject = true;

        var avatar = new GameObject[survivors.Length];
        var health = new GTHealth[survivors.Length];
        var rigs = new VRRig[survivors.Length];
        var pose = new PhysNetworking.PossessionPose { Position = spawn, Rotation = facing, Health = 100 };
        GTHealth.Instance = new GameObject("Lobby health").AddComponent<GTHealth>();
        if (monster == players[0])
        {
            owner.TryPossess();
            typeof(BeTheMonster).GetField("monster", Private).SetValue(mode, owner);
            mode.OnNetworkGameModeEvent("monster", monster.UserId, id);
        }
        else Event(monster, "monster", id);
        for (int i = 1; i < players.Length; i++) Deliver(players[i], "ready", "1");
        SendState();
        Require(Read().Phase == BeTheMonster.Phase.Hunt, "The host never started the five-player hunt.");

        for (int i = 0; i < survivors.Length; i++)
        {
            avatar[i] = new GameObject(Names[Array.IndexOf(players, survivors[i])]);
            var color = Colors[Array.IndexOf(players, survivors[i])];
            var cloth = MaterialOf(color);
            var dark = MaterialOf(color * .48f);
            Part(avatar[i].transform, PrimitiveType.Capsule, new(0, .91f, 0), new(.48f, .40f, .34f), cloth);
            rigs[i] = avatar[i].AddComponent<VRRig>();
            rigs[i].Creator = survivors[i];
            rigs[i].headMesh = Part(avatar[i].transform, PrimitiveType.Sphere, new(0, 1.38f, 0), new(.41f, .41f, .38f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                var arm = Part(avatar[i].transform, PrimitiveType.Capsule, new(side * .37f, .94f, .13f), new(.24f, .47f, .24f), cloth);
                arm.transform.localRotation = Quaternion.Euler(38f, 0, side * 29f);
                Part(avatar[i].transform, PrimitiveType.Capsule, new(side * .14f, .32f, 0), new(.18f, .33f, .21f), dark);
            }
            Label(avatar[i].transform, avatar[i].name, new(0, 1.78f, 0), .042f, Color.white);
            health[i] = avatar[i].AddComponent<GTHealth>();
            health[i].currentHealth = 25f;
            GlobalPlayerManager.Instance.ActiveRigs.Add(rigs[i]);
        }
        var title = Label(pitModel.transform, "PIT DRONE  /  " + Names[monsterIndex], new(0, 1.46f, 0), .05f,
            new Color(1f, .72f, .32f));
        var camera = new GameObject("Five player match camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.22f, .28f, .37f);
        camera.fieldOfView = 52f;
        RenderSettings.ambientLight = new Color(.48f, .5f, .55f);

        int defeated = 0;
        int[] impacts = { 43, 64, 85, 106 };
        for (int frame = 0; frame < 146; frame++)
        {
            float elapsed = frame / 12f;
            for (int i = defeated; i < survivors.Length; i++)
            {
                float distance = i == defeated ? Mathf.Lerp(2.45f, 1.18f, Mathf.InverseLerp(impacts[i] - 14, impacts[i], frame)) : 3.0f;
                float angle = (i * 1.74f + elapsed * .27f - 1f);
                avatar[i].transform.position = pose.Position +
                    new Vector3(Mathf.Sin(angle) * distance, 0f, Mathf.Cos(angle) * distance);
                avatar[i].transform.LookAt(new Vector3(pose.Position.x, 0f, pose.Position.z));
            }
            if (frame < 108)
            {
                var next = new Vector3(Mathf.Sin(elapsed * .60f) * 1.8f, 0f, 9f - Mathf.Min(7f, elapsed * .86f));
                Vector3 direction = avatar[Mathf.Min(defeated, 3)].transform.position - next;
                if (direction.sqrMagnitude > .05f) pose.Rotation = Quaternion.LookRotation(direction);
                pose.Position = next;
            }
            bool windingUp = defeated < 4 && frame >= impacts[defeated] - 5;
            SetClip(windingUp ? "bite" : frame < 108 ? "walk" : "idle");
            if (animator) animator.Update(1f / 12f);
            NetworkSystem.Instance.LocalPlayer = survivors[0];
            PhysNetworking.DeliverPossession(link.Cross(new[] { "gphyspossess", lobby[1], monster.UserId, id,
                "pose", Pack(JsonUtility.ToJson(pose)) }));
            pitModel.transform.SetPositionAndRotation(pose.Position, pose.Rotation);

            if (defeated < 4 && frame == impacts[defeated])
            {
                var victim = survivors[defeated];
                NetworkSystem.Instance.LocalPlayer = monster;
                NpcPossession.Active = new() { ControlledActor = owner };
                PhysNetworking.SpawnedObjectAndIDs[owner.gameObject] = id;
                Require(PhysNetworking.DamageFromPossession(owner, rigs[defeated], 25f, GTHealth.DamageType.Slash),
                    "The Pit Drone could not send its strike.");
                var strike = PhysNetworking.Sent.Last(packet => packet[0] == "gphyspossess" && packet[4] == "hit");
                var sent = link.Cross(strike);
                NetworkSystem.Instance.LocalPlayer = victim;
                GTHealth.Instance = health[defeated];
                PhysNetworking.DeliverPossession(sent);
                Require(GTHealth.Instance.currentHealth == 0 && GTHealth.Instance.Pain == GTHealth.DamageType.Slash,
                    "The victim did not receive the Pit Drone strike.");
                avatar[defeated].transform.Rotate(0, 0, 83f, Space.World);
                avatar[defeated].transform.position += Vector3.up * .27f;
                NetworkSystem.Instance.LocalPlayer = players[0];
                if (victim == players[0]) mode.OnNetworkGameModeEvent("out", victim.UserId);
                else Event(victim, "out");
                defeated++;
                PhysNetworking.SpawnedObjectAndIDs.Remove(owner.gameObject);
            }

            var focus = pose.Position + Vector3.up * .60f;
            if (frame < 24)
                camera.transform.position = focus + new Vector3(4.2f - frame * .06f, 5.6f, -5.8f);
            else
                camera.transform.position = focus + new Vector3(4.5f, 2.5f + (frame > 107 ? (frame - 107) * .025f : 0f), -3.65f);
            camera.transform.LookAt(focus);
            foreach (var person in avatar)
                if (person.transform.Find("Player name") is Transform label)
                    label.rotation = camera.transform.rotation;
            title.transform.rotation = camera.transform.rotation;
            capture(camera, $"pitdrone-match-{frame:000}.png", 960, 540);
        }
        NetworkSystem.Instance.LocalPlayer = players[0];
        SendState();
        var result = Read();
        Require(result.Phase == BeTheMonster.Phase.Results && result.Result == "The monster wins" &&
            result.Members.Count(member => member.Alive) == 1 && defeated == 4, "The host did not declare the Pit Drone the winner.");
        Debug.Log("MONSTER_FIVE_PLAYER_PASS four victim clients received pain. The host reported a Pit Drone win.");
        bundle.Unload(false);

        string[] Latest() => PhysNetworking.Sent.Last(packet => packet[0] == "gphysmode" && packet[5] == "state");
        BeTheMonster.Round Read() => JsonUtility.FromJson<BeTheMonster.Round>(Encoding.UTF8.GetString(
            Convert.FromBase64String(Latest()[6].Split(':')[2])));
        void SendState()
        {
            NetworkSystem.Instance.LocalPlayer = players[0];
            typeof(GameModeManager).GetField("nextPacket", Private).SetValue(manager, -1f);
            tick(manager);
        }
        void Deliver(NetPlayer player, string command, string payload) =>
            PhysNetworking.Deliver(link.Cross(new[] { lobby[0], lobby[1], player.UserId, lobby[3], lobby[4], command, payload }));
        void Event(NetPlayer player, params string[] fields) => Deliver(player, "event", Pack(JsonUtility.ToJson(new EventData { Fields = fields })));
        void SetClip(string clip)
        {
            if (!animator || !animator.isInitialized || animator.layerCount == 0) return;
            int hash = Animator.StringToHash("Base Layer." + clip);
            if (animator.HasState(0, hash) && animator.GetCurrentAnimatorStateInfo(0).fullPathHash != hash)
                animator.Play(hash);
        }
    }

    private static Material MaterialOf(Color color) => new(Shader.Find("Standard")) { color = color };
    private static GameObject Part(Transform parent, PrimitiveType shape, Vector3 offset, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
    private static TextMesh Label(Transform parent, string value, Vector3 offset, float size, Color color)
    {
        var go = new GameObject("Player name", typeof(TextMesh));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        var text = go.GetComponent<TextMesh>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
        text.text = value;
        text.fontSize = 50;
        text.characterSize = size;
        text.anchor = TextAnchor.MiddleCenter;
        text.color = color;
        return text;
    }
    private static string Pack(string input) => Convert.ToBase64String(Encoding.UTF8.GetBytes(input));
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
