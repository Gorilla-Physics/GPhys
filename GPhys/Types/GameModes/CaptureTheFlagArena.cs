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
using System.Threading.Tasks;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GPhys.Types.GameModes
{
    public sealed class CaptureTheFlagArena : GMap
    {
        public const string SceneId = "gp_ctf_switchyard";
        public override string RoomSceneName => SceneId;
        public override string RoomSceneNameTrimmed => SceneId;
        public override string RoomDisplayName => "Switchyard";
        internal override bool HasOwnNavigation => true;
        protected override bool CanSuspendRoom => false;
        protected override Vector3 GetSpawnPosition(Scene scene) => new(0f, 1.7f, -11f);

        private static readonly Color Red = new(.67f, .18f, .16f), Blue = new(.1f, .32f, .63f);
        private readonly List<Material> materials = new();
        private GameObject root;
        private Transform redFlag, blueFlag;
        private TextMesh[] boards;
        private NavMeshData navMesh;
        private NavMeshDataInstance navigation;

        protected override Task<Scene> LoadSceneAsync() => Task.FromResult(SceneManager.CreateScene(SceneId));

        protected override Task PrepareSceneAsync(Scene scene, Action<string> reportStatus)
        {
            Build(scene);
            BakeNavigation();
            return Task.CompletedTask;
        }

        internal static Vector3 TeamSpawn(int team) => new(team == 1 ? -28f : 28f, 1.7f, 0f);
        internal static bool IsInBounds(Vector3 position) =>
            Mathf.Abs(position.x) < 33f && Mathf.Abs(position.z) < 16f && position.y is > -3f and < 18f;
        internal bool Contains(Vector3 position) => IsInBounds(position);

        internal void Build(Scene scene)
        {
            root = new GameObject("Switchyard");
            MapObjectParent = root;
            SceneManager.MoveGameObjectToScene(root, scene);
            var floor = MaterialFor("Concrete", new Color(.35f, .39f, .42f));
            var steel = MaterialFor("Steel", new Color(.16f, .2f, .24f));
            var trim = MaterialFor("Yard markings", new Color(.91f, .75f, .37f));
            Block("Foundation", new Vector3(0f, -.55f, 0f), new Vector3(66f, 1.1f, 32f), floor);
            Block("North fence", new Vector3(0f, 2f, 16f), new Vector3(66f, 4f, .5f), steel);
            Block("South fence", new Vector3(0f, 2f, -16f), new Vector3(66f, 4f, .5f), steel);
            Block("Center stripe", new Vector3(0f, .012f, 0f), new Vector3(.24f, .02f, 28f), trim, false);
            foreach (int side in new[] { -1, 1 })
            {
                var team = MaterialFor(side < 0 ? "Red team" : "Blue team", side < 0 ? Red : Blue);
                Block("End fence", new Vector3(side * 33f, 2f, 0f), new Vector3(.5f, 4f, 32f), team);
                Block("Base back wall", new Vector3(side * 29.5f, 1.7f, 0f), new Vector3(.6f, 3.4f, 9f), team);
                Block("Capture pad", new Vector3(side * 23f, .1f, 0f), new Vector3(4f, .2f, 4f), team);
                Block("Depot roof", new Vector3(side * 25.5f, 3.5f, 0f), new Vector3(8.5f, .4f, 9f), team);
                foreach (int lane in new[] { -1, 1 })
                {
                    Block("Depot column", new Vector3(side * 21.5f, 1.75f, lane * 4.2f), new Vector3(.6f, 3.5f, .6f), steel);
                    Block("Side lane cover", new Vector3(side * 8f, 1f, lane * 8f), new Vector3(4.5f, 2f, 1.3f), team);
                    Block("Freight container", new Vector3(side * 15f, 1.4f, lane * 5.2f), new Vector3(5.5f, 2.8f, 2.4f), steel);
                    Block("Climb step", new Vector3(side * 11f, .55f, lane * 5.2f), new Vector3(1.5f, 1.1f, 2.4f), floor);
                }
                var flag = new GameObject(side < 0 ? "Red flag" : "Blue flag").transform;
                flag.SetParent(root.transform);
                var pole = Block("Pole", Vector3.zero, new Vector3(.09f, 2.2f, .09f), steel, false).transform;
                pole.SetParent(flag, false);
                pole.localPosition = Vector3.up * 1.1f;
                var banner = Block("Flag", Vector3.zero, new Vector3(1f, .72f, .12f), team, false).transform;
                banner.SetParent(flag, false);
                banner.localPosition = new Vector3(.47f, 1.8f, 0f);
                if (side < 0) redFlag = flag; else blueFlag = flag;
            }

            var sun = new GameObject("Switchyard sun").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            sun.transform.rotation = Quaternion.Euler(50f, -24f, 0f);
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;

            boards = new[] { Board(new Vector3(0f, 3.1f, 15.4f), 0f), Board(new Vector3(0f, 3.1f, -15.4f), 180f) };
            DrawFlags(new CaptureTheFlag.State(), "SWITCHYARD");
        }

        private TextMesh Board(Vector3 position, float yaw)
        {
            var board = new GameObject("Scoreboard");
            board.transform.SetParent(root.transform);
            board.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var text = board.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            board.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.fontSize = 96;
            text.characterSize = .14f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.white;
            return text;
        }

        internal void DrawFlags(CaptureTheFlag.State state, string score)
        {
            if (!redFlag || !blueFlag) return;
            redFlag.position = state.Red.Position;
            blueFlag.position = state.Blue.Position;
            foreach (var board in boards)
                if (board.text != score) board.text = score;
        }

        private Material MaterialFor(string title, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = title };
            material.color = color;
            materials.Add(material);
            return material;
        }

        private GameObject Block(string title, Vector3 position, Vector3 dimensions, Material material, bool solid = true)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = title;
            block.transform.SetParent(root.transform, false);
            block.transform.localPosition = position;
            block.transform.localScale = dimensions;
            block.GetComponent<Renderer>().sharedMaterial = material;
            if (solid) block.AddComponent<GorillaSurfaceOverride>().overrideIndex = 0;
            else block.GetComponent<Collider>().enabled = false;
            return block;
        }

        private void BakeNavigation()
        {
            var sources = new List<NavMeshBuildSource>();
            foreach (var box in root.GetComponentsInChildren<BoxCollider>())
                if (box.enabled)
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Box,
                        size = box.size,
                        transform = box.transform.localToWorldMatrix * Matrix4x4.Translate(box.center)
                    });
            var bounds = new Bounds(new Vector3(0f, 8f, 0f), new Vector3(70f, 20f, 36f));
            navMesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, bounds, Vector3.zero, Quaternion.identity);
            navigation = PathFinder.RegisterMapNavigation(navMesh);
        }

        protected override void OnRoomLoad() { }
        protected override void OnRoomUnload()
        {
            if (navigation.valid) navigation.Remove();
            if (navMesh) UnityEngine.Object.Destroy(navMesh);
            navMesh = null;
            foreach (var material in materials) UnityEngine.Object.Destroy(material);
            materials.Clear();
        }
    }
}
