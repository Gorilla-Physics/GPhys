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

#if UNITY_EDITOR
using GPhys.Types;
using GPhys.Types.Blobulator;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class GelPortalRegression
{
    internal static void Run()
    {
        var source = MakePortal("Gel entrance", Vector3.zero, Vector3.forward);
        var exit = MakePortal("Gel exit", Vector3.right * 10, Vector3.right);
        source.OtherPortal = exit;
        exit.OtherPortal = source;
        var entryWall = Wall("Gel entrance wall", Vector3.back * .15f, new Vector3(6, 6, .3f));
        var exitWall = Wall("Gel exit wall", new Vector3(9.85f, 0, 0), new Vector3(.3f, 6, 6));
        source.Wall = entryWall;
        exit.Wall = exitWall;
        Physics.SyncTransforms();

        Vector3 position = Vector3.forward * .8f, velocity = Vector3.back * 6;
        bool blocked = BlobPortalTransit.Move(ref position, ref velocity, .3f, .05f, null, out _);
        Require(!blocked && Vector3.Distance(position, new Vector3(11.002f, 0, 0)) < .004f &&
            Vector3.Distance(velocity, Vector3.right * 6) < .001f,
            "Gel did not preserve the remaining movement and velocity through an angled portal pair.");

        position = Vector3.forward * .07f; velocity = Vector3.back;
        Require(!BlobPortalTransit.Move(ref position, ref velocity, .04f, .05f, null, out _) && position.z > 0,
            "Gel splatted while its sphere entered the opening ahead of its centre.");
        Require(!BlobPortalTransit.Move(ref position, ref velocity, .1f, .05f, null, out _) && position.x > 10,
            "A slow blob could not complete a crossing on its next frame.");

        var obstruction = Wall("Gel source obstruction", Vector3.forward * .4f, Vector3.one * .1f);
        Physics.SyncTransforms();
        position = Vector3.forward * .8f; velocity = Vector3.back * 6;
        Require(BlobPortalTransit.Move(ref position, ref velocity, .3f, .05f, null, out var hit) && hit.collider == obstruction,
            "Gel bypassed an unrelated collider in front of the entrance.");
        obstruction.enabled = false;
        var landing = Wall("Gel destination obstruction", new Vector3(10.5f, 0, 0), Vector3.one * .1f);
        Physics.SyncTransforms();
        position = Vector3.forward * .8f; velocity = Vector3.back * 6;
        Require(BlobPortalTransit.Move(ref position, ref velocity, .3f, .05f, null, out hit) && hit.collider == landing && position.x >= 10,
            "Gel did not sweep for a landing beyond the exit in the same frame.");
        landing.enabled = false;

        position = new Vector3(1.2f, 0, .8f); velocity = Vector3.back * 6;
        Require(BlobPortalTransit.Move(ref position, ref velocity, .3f, .05f, null, out hit) && hit.collider == entryWall,
            "Gel outside the aperture passed through the supporting wall.");
        position = Vector3.forward * .8f; velocity = Vector3.back * 6;
        exit.IsPlaced = false;
        Require(BlobPortalTransit.Move(ref position, ref velocity, .3f, .05f, null, out hit) && hit.collider == entryWall,
            "An unlinked portal swallowed a gel impact.");
        exit.IsPlaced = true;
        Require(BlobPortalTransit.IsOpening(entryWall, Vector3.zero, .05f) &&
            !BlobPortalTransit.IsOpening(entryWall, Vector3.right * 1.2f, .05f),
            "Gel contact painting did not distinguish the aperture from its rim.");

        // A sufficiently long step can cross a second pair after emerging from the first.
        var second = MakePortal("Gel second entrance", Vector3.right * 11, Vector3.left);
        var secondExit = MakePortal("Gel second exit", Vector3.forward * 20, Vector3.up);
        second.OtherPortal = secondExit;
        secondExit.OtherPortal = second;
        position = Vector3.forward * .8f; velocity = Vector3.back * 6;
        Require(!BlobPortalTransit.Move(ref position, ref velocity, .5f, .05f, null, out _) &&
            position.z > 19 && position.y > 1 && Vector3.Distance(velocity, Vector3.up * 6) < .001f,
            "A high-speed gel particle could not traverse two portal pairs in a frame.");

        BlobulatorFixture.Report("Gel portals: angled momentum, slow crossings, same-frame exit collisions, solid rims, inactive links and chained crossings.");
        foreach (var go in new[] { source.gameObject, exit.gameObject, second.gameObject, secondExit.gameObject,
            entryWall.gameObject, exitWall.gameObject, obstruction.gameObject, landing.gameObject }) Object.DestroyImmediate(go);
    }

    static Portal MakePortal(string name, Vector3 position, Vector3 normal)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal));
        return go.AddComponent<Portal>();
    }

    static BoxCollider Wall(string name, Vector3 position, Vector3 size)
    {
        var wall = new GameObject(name).AddComponent<BoxCollider>();
        wall.transform.position = position;
        wall.size = size;
        return wall;
    }

    static void Require(bool value, string message) => BlobulatorFixture.Require(value, message);
}
#endif
