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
using System.IO;
using System.Linq;
using GorillaLocomotion;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class PortalTraversalFixture
{
    private const string Key = "PortalTraversalFixture.Pending";

    public static void Begin()
    {
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        try
        {
            string output = Path.GetFullPath("PortalOutput");
            Directory.CreateDirectory(output);
            var shader = Shader.Find("FX/MirrorReflection_URP");
            Require(shader && !ShaderUtil.ShaderHasError(shader), "The portal shader did not compile.");
            var entrance = MakePortal("Entrance", Vector3.zero, Vector3.forward, shader);
            var exit = MakePortal("Exit", Vector3.right * 10f, Vector3.right, shader);
            entrance.OtherPortal = exit;
            exit.OtherPortal = entrance;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Entrance supporting wall";
            wall.transform.position = Vector3.back * .12f;
            wall.transform.localScale = new Vector3(7f, 5f, .2f);
            wall.GetComponent<MeshRenderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            wall.GetComponent<MeshRenderer>().material.SetColor("_BaseColor", new Color(.16f, .2f, .24f));
            Physics.SyncTransforms();

            var source = entrance.Pose;
            var destination = exit.Pose;
            var rotate = source.RotationTo(destination);
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.transform.localScale = Vector3.one * .2f;
            prop.transform.position = Vector3.forward * .34f;
            var body = prop.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = Vector3.back * 4f;
            body.angularVelocity = Vector3.up * 1.2f;
            prop.AddComponent<PortalObject>();
            await WaitFor(() => body.position.x > 9f, "The prop never traversed the portal.");
            Require(Vector3.Distance(body.linearVelocity, rotate * (Vector3.back * 4f)) < .04f &&
                Vector3.Distance(body.angularVelocity, rotate * (Vector3.up * 1.2f)) < .06f,
                "Prop velocity or angular velocity was not carried through the portal.");
            Require(entrance.Wall == wall.GetComponent<Collider>() &&
                !Physics.GetIgnoreCollision(prop.GetComponent<Collider>(), entrance.Wall),
                "The supporting wall was not detected or its prop collision was not restored.");
            prop.SetActive(false);
            Vector3 handStart = Vector3.forward * .25f;
            Vector3 handEnd = Vector3.back * .35f;
            Require(Portal.CanTrackHand(Vector3.forward, handStart, handEnd, .025f, 1) &&
                !Portal.CanTrackHand(Vector3.forward + Vector3.right * 2, handStart + Vector3.right * 2,
                    handEnd + Vector3.right * 2, .025f, 1), "Hand tracking did not stay inside the portal aperture.");
            var obstruction = new GameObject("Unrelated wall in the hand path").AddComponent<BoxCollider>();
            obstruction.transform.position = Vector3.back * .3f;
            obstruction.size = Vector3.one * .04f;
            Physics.SyncTransforms();
            Require(!Portal.CanTrackHand(Vector3.forward, handStart, handEnd, .025f, 1),
                "The portal hand path bypassed an unrelated collider.");
            obstruction.enabled = false;

            var player = GTPlayer.Instance;
            var root = new GameObject("Fixture GorillaPlayer");
            root.transform.position = Vector3.forward * .3f;
            var playerBody = root.AddComponent<Rigidbody>();
            playerBody.useGravity = false;
            var torso = root.AddComponent<CapsuleCollider>();
            torso.radius = .18f;
            torso.height = .6f;
            var head = new GameObject("Fixture head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = Vector3.up * .4f;
            player.transform = root.transform;
            player.bodyCollider = torso;
            player.headCollider = head.AddComponent<SphereCollider>();
            ((SphereCollider)player.headCollider).radius = .12f;
            var cosmetics = new GameObject("Fixture cosmetics");
            cosmetics.transform.SetParent(root.transform, false);
            FixturePortalBindings.NativeTeleports = 0;
            playerBody.linearVelocity = Vector3.back * 3f;
            await WaitFor(() => FixturePortalBindings.NativeTeleports > 0, "The player never crossed the portal.");
            Require(FixturePortalBindings.NativeTeleports == 1 && cosmetics.transform.parent == root.transform &&
                destination.Side(player.bodyCollider.bounds.center) > .1f &&
                Vector3.Distance(playerBody.linearVelocity, rotate * (Vector3.back * 3f)) < .04f,
                "The player did not move the original rig and its attachments through with the correct velocity.");
            root.SetActive(false);

            var left = entrance.gameObject.AddComponent<MirrorReflection>();
            var right = exit.gameObject.AddComponent<MirrorReflection>();
            left.tuffrender = entrance.GetComponent<MeshRenderer>();
            right.tuffrender = exit.GetComponent<MeshRenderer>();
            left.linkedPortal = right;
            right.linkedPortal = left;
            left.Init();
            right.Init();
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.transform.position = destination.Center + destination.Normal * 1.3f + Vector3.right * .05f;
            marker.transform.localScale = Vector3.one * .8f;
            marker.GetComponent<MeshRenderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            marker.GetComponent<MeshRenderer>().material.SetColor("_BaseColor", Color.red);
            var rig = new GameObject("Fixture rig");
            rig.transform.position = Vector3.forward * .65f;
            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = "Fixture hand mesh";
            hand.transform.SetParent(rig.transform);
            hand.transform.position = Vector3.right * .24f + Vector3.forward * .3f;
            hand.transform.localScale = Vector3.one * .22f;
            hand.GetComponent<MeshRenderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            hand.GetComponent<MeshRenderer>().material.SetColor("_BaseColor", Color.green);
            left.LocalRig = () => rig;

            using (var frames = new GoldSrcCampaignVideo.Frames(output))
            {
                hand.GetComponent<Renderer>().gameObject.layer = 2;
                frames.Capture(Vector3.forward * 2.5f, Quaternion.LookRotation(Vector3.back));
                Require(CountColor(frames.Pixels, 1) == 0, "The rig preview appeared before the hand reached the portal.");
                hand.transform.position = Vector3.right * .24f - Vector3.forward * .04f;
                Physics.SyncTransforms();
                int frame = Time.frameCount;
                await WaitFor(() => Time.frameCount > frame, "The next avatar pose was never rendered.");
                frames.Capture(Vector3.forward * 2.5f, Quaternion.LookRotation(Vector3.back));
                int red = CountColor(frames.Pixels, 0), green = CountColor(frames.Pixels, 1);
                Require(red > 100 && green > 50, $"Portal camera did not show the exit and reaching hand ({red} red, {green} green).");
            }
            VerifyEyeImages(shader, output);
            Debug.Log("Portal traversal passed with preserved spin and momentum, a single native player teleport, visible reaching hand, and separate eye images.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static int CountColor(byte[] pixels, int channel)
    {
        int count = 0;
        for (int i = 0; i < pixels.Length; i += 3)
            if (pixels[i + channel] > 155 && pixels[i + 1 - channel] < 60) count++;
        return count;
    }

    private static Portal MakePortal(string name, Vector3 point, Vector3 normal, Shader shader)
    {
        var surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
        surface.name = name;
        surface.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, normal));
        surface.transform.localScale = new Vector3(.2f, 1f, .2f);
        surface.GetComponent<MeshCollider>().enabled = false;
        surface.AddComponent<BoxCollider>().size = new Vector3(10f, .01f, 10f);
        surface.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader);
        var portal = surface.AddComponent<Portal>();
        portal.IsPlaced = true;
        return portal;
    }

    private static async Awaitable WaitFor(Func<bool> predicate, string failure)
    {
        float deadline = Time.realtimeSinceStartup + 5f;
        while (!predicate() && Time.realtimeSinceStartup < deadline) await Awaitable.NextFrameAsync();
        Require(predicate(), failure);
    }

    private static void VerifyEyeImages(Shader shader, string output)
    {
        const int size = 128;
        var target = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = 2
        });
        Require(target.Create(), "Could not create the two-eye portal output.");
        var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
        face.SetActive(false);
        var material = new Material(shader);
        Texture2D red = Solid(Color.red), green = Solid(Color.green);
        material.SetTexture("_ReflectionTexLeft", red);
        material.SetTexture("_ReflectionTexRight", green);
        using var commands = new CommandBuffer();
        commands.SetRenderTarget(target, 0, CubemapFace.Unknown, -1);
        commands.ClearRenderTarget(true, true, Color.black);
        var proj = Matrix4x4.Perspective(60, 1, .1f, 30f);
        var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
        commands.SetViewProjectionMatrices(view, proj);
        XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.right * .032f), proj, true, 0);
        XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.left * .032f), proj, true, 1);
        XRBuiltinShaderConstants.SetBuiltinShaderConstants(commands);
        var stereo = GlobalKeyword.Create("STEREO_INSTANCING_ON");
        commands.EnableKeyword(stereo);
        commands.SetInstanceMultiplier(2);
        commands.DrawMesh(face.GetComponent<MeshFilter>().sharedMesh,
            Matrix4x4.TRS(Vector3.forward * 3f, Quaternion.identity, Vector3.one * 2), material);
        commands.SetInstanceMultiplier(1);
        commands.DisableKeyword(stereo);
        Graphics.ExecuteCommandBuffer(commands);
        var read = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32);
        read.WaitForCompletion();
        Require(!read.hasError && read.layerCount == 2, "Could not read both portal eye slices.");
        var left = read.GetData<Color32>(0).ToArray();
        var right = read.GetData<Color32>(1).ToArray();
        Require(left.Count(pixel => pixel.r > 160 && pixel.g < 30) > 1000 &&
            right.Count(pixel => pixel.g > 160 && pixel.r < 30) > 1000, "The portal shader did not select one texture per eye.");
        var image = new Texture2D(size * 2, size, TextureFormat.RGB24, false);
        image.SetPixels32(0, 0, size, size, left);
        image.SetPixels32(size, 0, size, size, right);
        File.WriteAllBytes(Path.Combine(output, "portal-stereo.png"), image.EncodeToPNG());
        foreach (var asset in new Object[] { target, material, face, red, green, image }) Object.Destroy(asset);
    }

    private static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private static void Require(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
}
