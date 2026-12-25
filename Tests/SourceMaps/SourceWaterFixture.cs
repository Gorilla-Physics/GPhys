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
using System.Linq;
using GPhys.Types.Maps.Source;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal static class SourceWaterFixture
{
    internal static void Verify(SourceBsp bsp, SourceGeometry geometry)
    {
        static void Check(bool success, string error)
        {
            if (!success) throw new InvalidOperationException("water: " + error);
        }

        var water = geometry.WaterPhysics;
        Check(water.HasWater && Mathf.Approximately(water.Density, 1000), "water surfaceprop");
        Vector3 surface = SourceBsp.World(new Vector3(2300, -2630, -48));
        var bounds = new Bounds(surface, Vector3.one);
        Check(water.Surface(bounds, out float top, out _) && Mathf.Abs(top - surface.y) < .005f, "pool plane");
        foreach (int level in new[] { 0, 1, 2, 3 })
        {
            bounds.center = surface + Vector3.up * (new[] { .75f, .25f, -.25f, -.75f })[level];
            Check(water.Level(bounds, bounds.center + Vector3.up * .45f) == level, "water level " + level);
        }

        Vector3 Swim(Vector3 v, Vector2 move, bool jump = false) =>
            SourceWaterPhysics.WaterMove(v, Vector3.forward, Vector3.right, move, jump, false, 4, .02f);
        Check(Mathf.Abs(Swim(Vector3.zero, Vector2.zero).y + 60 * SourceBsp.Units * .16f) < .0001f, "idle sink");
        Check(Mathf.Abs(Swim(Vector3.zero, Vector2.zero, true).y - .64f) < .0001f, "jump rise");
        Check(Mathf.Abs(Swim(Vector3.forward * 4, Vector2.up).z - 3.68f) < .0001f, "water friction");
        Check(Mathf.Abs(Swim(Vector3.zero, Vector2.up).z - .64f) < .0001f, "water acceleration");

        var test = SceneManager.CreateScene("Source buoyancy test", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var physics = test.GetPhysicsScene();
        try
        {
            var host = new GameObject("pool io");
            SceneManager.MoveGameObjectToScene(host, test);
            var io = host.AddComponent<SourceEntityIO>();
            io.WaterPhysics = water;
            var cube = new GameObject("water probe");
            SceneManager.MoveGameObjectToScene(cube, test);
            var box = cube.AddComponent<BoxCollider>();
            var shape = new SourceBuoyancy.Hull(box);
            Check(Mathf.Abs(shape.Volume - 1) < .001f && Mathf.Abs(shape.Below(0, out var moment) - .5f) < .001f &&
                Mathf.Abs(moment.y + .125f) < .001f, "half a cube or its first moment");
            cube.transform.rotation = Quaternion.Euler(29, 15, 36);
            Physics.SyncTransforms();
            Check(Mathf.Abs(shape.Below(0, out _) - .5f) < .001f, "rotated hull clipping");
            cube.SetActive(false);

            float[] density = { 700, 900, 500, 2700 };
            float[] mass = { 30, 10, 35, 30 };
            var depths = new float[4];
            for (int i = 0; i < density.Length; i++)
            {
                var entity = bsp.Entities.Single(e => e.Keys.Get("targetname") == "pool_prop_" + i);
                var original = geometry.Props[entity];
                var obj = Object.Instantiate(original);
                obj.transform.SetParent(null);
                SceneManager.MoveGameObjectToScene(obj, test);
                io.Add(entity, obj);
                var body = obj.GetComponent<Rigidbody>();
                Check(body && !body.isKinematic && obj.GetComponent<Collider>(), $"missing imported body {i}");
                var profile = water.CreateProfile(body, "");
                Check(Mathf.Abs(profile.Density - density[i]) < .01f && Mathf.Abs(body.mass - mass[i]) < .01f,
                    $"prop {i} density {profile.Density}, mass {body.mass}");
                body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
                body.sleepThreshold = 0;
                const float dt = .02f;
                for (int step = 0; step < 600; step++)
                {
                    profile.Apply(water, dt);
                    physics.Simulate(dt);
                }
                depths[i] = profile.Submerged(water, out _);
                if (i < 3)
                    Check(Mathf.Abs(depths[i] - density[i] / water.Density) < .045f && Mathf.Abs(body.linearVelocity.y) < .10f,
                        $"prop {i} settled at {depths[i]}, velocity {body.linearVelocity.y}, y {body.position.y}");
                else Check(body.position.y < top - 1f, "steel drum floated");
                if (i == 0)
                {
                    body.constraints = RigidbodyConstraints.None;
                    body.linearVelocity = Vector3.right * 2;
                    body.angularVelocity = Vector3.up * 3;
                    body.angularDamping = 0;
                    body.linearDamping = 0;
                    profile.Apply(water, dt);
                    physics.Simulate(dt);
                    Check(body.linearVelocity.x < 1.99f && body.angularVelocity.y < 2.99f, "linear or angular drag missing");
                }
                obj.SetActive(false);
            }
            Debug.Log($"Source buoyancy verified: crate {depths[0]:F3}, melon {depths[1]:F3}, floating barrel {depths[2]:F3}, steel sank, drag and water movement.");
        }
        finally { SceneManager.UnloadSceneAsync(test); }
    }
}
