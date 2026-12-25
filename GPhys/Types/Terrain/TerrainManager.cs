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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Terrain
{
    public class TerrainManager : Singleton<TerrainManager>
    {
        public Material terrainMaterial;
        public float terrainScale = 100f;
        public int terrainResolution = 513;
        public float terrainHeight = 30f;

        public bool generateColliders = true;
        public PhysicsMaterial terrainPhysicsMaterial;

        public bool enableRealTimeEditing = true;
        public float brushSize = 5f;
        public float brushStrength = 2f;
        public TerrainEditMode editMode = TerrainEditMode.Raise;
        public LayerMask editableLayers = -1;
        public Material brushVisualizationMaterial;

        public bool useVRControls = true;
        public bool usePCControls = true;
        public float editCooldown = 0.1f;

        private Dictionary<int, TerrainData> terrainDataCache = new Dictionary<int, TerrainData>();
        private Dictionary<int, GameObject> activeTerrains = new Dictionary<int, GameObject>();
        private Dictionary<int, TerrainEditState> terrainEditStates = new Dictionary<int, TerrainEditState>();

        private bool isEditing = false;
        private float lastEditTime = 0f;
        private GameObject brushVisualizer;
        private int activeBrushTerrain = -1;
        private Vector3 lastBrushPosition;

        private const string URP_LIT_SHADER = "Universal Render Pipeline/Lit";
        private const string URP_UNLIT_SHADER = "Universal Render Pipeline/Unlit";

        public enum TerrainEditMode
        {
            Raise,
            Lower,
            Flatten,
            Smooth,
            Paint
        }

        private class TerrainEditState
        {
            public int width;
            public int height;
            public float[,] heightMap;
            public bool needsMeshUpdate = false;
            public Coroutine updateCoroutine;

            public TerrainEditState(int w, int h)
            {
                width = w;
                height = h;
                heightMap = new float[w + 1, h + 1];
            }
        }

        public class TerrainData
        {
            public class TerrainVertex
            {
                public float x;
                public float y;
                public float z;

                public TerrainVertex(float x, float y, float z)
                {
                    this.x = x;
                    this.y = y;
                    this.z = z;
                }

                public Vector3 ToVector3() => new Vector3(x, y, z);
            }

            public List<TerrainVertex> vertices = new List<TerrainVertex>();
            public List<int> triangles = new List<int>();
            public List<Vector2> uvs = new List<Vector2>();
            public int id;
            public string name;
            public bool hasCollider;

            public TerrainData(int id, string name = "Terrain")
            {
                this.id = id;
                this.name = name;
                this.hasCollider = false;
            }

            public void AddVertex(float x, float y, float z)
            {
                vertices.Add(new TerrainVertex(x, y, z));
            }

            public void AddTriangle(int v1, int v2, int v3)
            {
                triangles.Add(v1);
                triangles.Add(v2);
                triangles.Add(v3);
            }

            public void GenerateUVs()
            {
                uvs.Clear();
                foreach (var vertex in vertices)
                {
                    uvs.Add(new Vector2(vertex.x / TerrainManager.Instance.terrainScale, vertex.z / TerrainManager.Instance.terrainScale));
                }
            }

            public Mesh ToMesh()
            {
                Mesh mesh = new Mesh();
                mesh.name = $"{name}_Mesh";

                Vector3[] meshVertices = new Vector3[vertices.Count];
                for (int i = 0; i < vertices.Count; i++)
                {
                    meshVertices[i] = vertices[i].ToVector3();
                }

                mesh.vertices = meshVertices;
                mesh.triangles = triangles.ToArray();
                mesh.uv = uvs.ToArray();
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                return mesh;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            CreateBrushVisualizer();
            Log.Info("[TerrainManager] TerrainManager initialized with real-time editing support");
        }

        private void CreateBrushVisualizer()
        {
            brushVisualizer = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            brushVisualizer.name = "TerrainBrushVisualizer";

            var collider = brushVisualizer.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            var renderer = brushVisualizer.GetComponent<Renderer>();
            if (brushVisualizationMaterial != null)
            {
                renderer.material = brushVisualizationMaterial;
            }
            else
            {
                var material = new Material(Shader.Find(URP_UNLIT_SHADER));
                material.color = new Color(0f, 1f, 0f, 0.5f);
                material.SetFloat("_Mode", 2);   
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = 3000;
                renderer.material = material;
            }

            brushVisualizer.SetActive(false);
        }

        public TerrainData CreateTerrain(int id, string name = "Terrain", int width = 10, int height = 10)
        {
            if (terrainDataCache.ContainsKey(id))
            {
                Log.Warn($"[TerrainManager] Terrain with ID {id} already exists");
                return terrainDataCache[id];
            }

            TerrainData terrain = new TerrainData(id, name);
            GenerateTerrainMesh(terrain, width, height);
            terrainDataCache[id] = terrain;

            if (enableRealTimeEditing)
            {
                terrainEditStates[id] = new TerrainEditState(width, height);
                InitializeHeightMap(id, terrain, width, height);
            }

            Log.Info($"[TerrainManager] Created terrain '{name}' with ID {id}");
            return terrain;
        }

        private void InitializeHeightMap(int terrainId, TerrainData terrain, int width, int height)
        {
            var editState = terrainEditStates[terrainId];

            for (int z = 0; z <= height; z++)
            {
                for (int x = 0; x <= width; x++)
                {
                    int vertexIndex = z * (width + 1) + x;
                    if (vertexIndex < terrain.vertices.Count)
                    {
                        editState.heightMap[x, z] = terrain.vertices[vertexIndex].y;
                    }
                }
            }
        }

        private void GenerateTerrainMesh(TerrainData terrain, int width, int height)
        {
            for (int z = 0; z <= height; z++)
            {
                for (int x = 0; x <= width; x++)
                {
                    float y = Mathf.PerlinNoise(x * 0.1f, z * 0.1f) * terrainHeight;
                    terrain.AddVertex(x * terrainScale / width, y, z * terrainScale / height);
                }
            }

            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = z * (width + 1) + x;

                    terrain.AddTriangle(i, i + width + 1, i + 1);
                    terrain.AddTriangle(i + 1, i + width + 1, i + width + 2);
                }
            }

            terrain.GenerateUVs();
        }

        public GameObject SpawnTerrain(int terrainId, Vector3 position = default(Vector3))
        {
            if (!terrainDataCache.ContainsKey(terrainId))
            {
                Log.Error($"[TerrainManager] No terrain data found for ID {terrainId}");
                return null;
            }

            if (activeTerrains.ContainsKey(terrainId))
            {
                Log.Warn($"[TerrainManager] Terrain with ID {terrainId} is already spawned");
                return activeTerrains[terrainId];
            }

            TerrainData terrainData = terrainDataCache[terrainId];
            GameObject terrainObj = new GameObject($"Terrain_{terrainData.name}_{terrainId}");
            terrainObj.transform.position = position;

            MeshRenderer meshRenderer = terrainObj.AddComponent<MeshRenderer>();
            MeshFilter meshFilter = terrainObj.AddComponent<MeshFilter>();

            Mesh terrainMesh = terrainData.ToMesh();
            meshFilter.mesh = terrainMesh;

            if (terrainMaterial != null)
            {
                meshRenderer.material = terrainMaterial;
            }
            else
            {
                meshRenderer.material = new Material(Shader.Find(URP_LIT_SHADER));
                Log.Warn("[TerrainManager] No terrain material assigned, using default Standard shader");
            }

            if (generateColliders && !terrainData.hasCollider)
            {
                MeshCollider collider = terrainObj.AddComponent<MeshCollider>();
                collider.sharedMesh = terrainMesh;
                collider.convex = false;

                if (terrainPhysicsMaterial != null)
                {
                    collider.material = terrainPhysicsMaterial;
                }

                terrainData.hasCollider = true;
            }

            if (enableRealTimeEditing)
            {
                var editComponent = terrainObj.AddComponent<TerrainEditComponent>();
                editComponent.terrainId = terrainId;
                editComponent.manager = this;
            }

            activeTerrains[terrainId] = terrainObj;
            Log.Info($"[TerrainManager] Spawned terrain '{terrainData.name}' at {position}");

            return terrainObj;
        }

        private void Update()
        {
            if (!enableRealTimeEditing) return;

            HandleTerrainEditing();
            UpdateBrushVisualization();
        }

        private void HandleTerrainEditing()
        {
            bool shouldEdit = false;
            Vector3 editPosition = Vector3.zero;

            if (useVRControls && IsVRControllerTriggerPressed())
            {
                var raycastResult = GetVRControllerRaycast();
                shouldEdit = true;
                editPosition = raycastResult.point;
            }

            if (usePCControls && (Mouse.current?.leftButton.isPressed == true || Keyboard.current?.spaceKey.isPressed == true))
            {
                var raycastResult = GetMouseRaycast();
                    shouldEdit = true;
                    editPosition = raycastResult.point;
            }

            HandleEditModeInput();

            if (shouldEdit && Time.time - lastEditTime >= editCooldown)
            {
                PerformTerrainEdit(editPosition);
                lastEditTime = Time.time;
                isEditing = true;
            }
            else if (isEditing)
            {
                isEditing = false;
                activeBrushTerrain = -1;
            }
        }

        private void HandleEditModeInput()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) editMode = TerrainEditMode.Raise;
                if (Keyboard.current.digit2Key.wasPressedThisFrame) editMode = TerrainEditMode.Lower;
                if (Keyboard.current.digit3Key.wasPressedThisFrame) editMode = TerrainEditMode.Flatten;
                if (Keyboard.current.digit4Key.wasPressedThisFrame) editMode = TerrainEditMode.Smooth;
                if (Keyboard.current.digit5Key.wasPressedThisFrame) editMode = TerrainEditMode.Paint;

                var scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
                if (scroll != 0f && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed))
                {
                    brushSize = Mathf.Clamp(brushSize + scroll * 0.5f, 0.5f, 20f);
                }

                if (Keyboard.current.leftBracketKey.wasPressedThisFrame)
                    brushStrength = Mathf.Max(0.1f, brushStrength - 0.5f);
                if (Keyboard.current.rightBracketKey.wasPressedThisFrame)
                    brushStrength = Mathf.Min(10f, brushStrength + 0.5f);
            }
        }

        private bool IsVRControllerTriggerPressed()
        {
            try
            {
                if (typeof(ControllerInputPoller).GetField("instance") != null)
                {
                    var poller = ControllerInputPoller.instance;
                    return poller != null && (poller.rightControllerIndexFloat > 0.7f || poller.leftControllerIndexFloat > 0.7f);
                }
            }
            catch (System.Exception swallowed)
            {
                Log.Chatty($"TerrainManager.IsVRControllerTriggerPressed shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
            }
            return false;
        }

        private RaycastHit GetVRControllerRaycast()
        {
            var camera = Camera.main;
            if (camera != null)
            {
                Ray ray = new Ray(camera.transform.position, camera.transform.forward);
                Physics.Raycast(ray, out RaycastHit hit, 100f, editableLayers);
                return hit;
            }
            return new RaycastHit();
        }

        private RaycastHit GetMouseRaycast()
        {
            var camera = Camera.main;
            var mouse = Mouse.current;

            if (camera != null && mouse != null)
            {
                Vector2 mousePos = mouse.position.ReadValue();
                Ray ray = camera.ScreenPointToRay(mousePos);
                Physics.Raycast(ray, out RaycastHit hit, 100f, editableLayers);
                return hit;
            }
            return new RaycastHit();
        }

        private void PerformTerrainEdit(Vector3 worldPosition)
        {
            int terrainId = FindTerrainAtPosition(worldPosition);
            if (terrainId == -1) return;

            if (!terrainEditStates.ContainsKey(terrainId)) return;

            var editState = terrainEditStates[terrainId];
            var terrainData = terrainDataCache[terrainId];
            var terrainObject = activeTerrains[terrainId];

            Vector3 localPos = terrainObject.transform.InverseTransformPoint(worldPosition);

            int centerX = Mathf.RoundToInt((localPos.x / terrainScale) * editState.width);
            int centerZ = Mathf.RoundToInt((localPos.z / terrainScale) * editState.height);

            ApplyBrushEffect(editState, terrainData, centerX, centerZ, localPos.y);

            editState.needsMeshUpdate = true;

            if (editState.updateCoroutine == null)
            {
                editState.updateCoroutine = StartCoroutine(UpdateTerrainMesh(terrainId));
            }

            activeBrushTerrain = terrainId;
            lastBrushPosition = worldPosition;
        }

        private void ApplyBrushEffect(TerrainEditState editState, TerrainData terrainData, int centerX, int centerZ, float targetHeight)
        {
            int brushRadius = Mathf.RoundToInt(brushSize);
            float brushStrengthDelta = brushStrength * Time.deltaTime;

            for (int z = centerZ - brushRadius; z <= centerZ + brushRadius; z++)
            {
                for (int x = centerX - brushRadius; x <= centerX + brushRadius; x++)
                {
                    if (x < 0 || x >= editState.width + 1 || z < 0 || z >= editState.height + 1) continue;

                    float distance = Vector2.Distance(new Vector2(x, z), new Vector2(centerX, centerZ));
                    if (distance > brushSize) continue;

                    float falloff = 1f - (distance / brushSize);
                    falloff = Mathf.Pow(falloff, 2f);   

                    float currentHeight = editState.heightMap[x, z];
                    float newHeight = currentHeight;

                    switch (editMode)
                    {
                        case TerrainEditMode.Raise:
                            newHeight += brushStrengthDelta * falloff;
                            break;

                        case TerrainEditMode.Lower:
                            newHeight -= brushStrengthDelta * falloff;
                            break;

                        case TerrainEditMode.Flatten:
                            newHeight = Mathf.Lerp(currentHeight, targetHeight, brushStrengthDelta * falloff * 0.1f);
                            break;

                        case TerrainEditMode.Smooth:
                            float smoothedHeight = GetSmoothedHeight(editState, x, z);
                            newHeight = Mathf.Lerp(currentHeight, smoothedHeight, brushStrengthDelta * falloff * 0.2f);
                            break;
                    }

                    editState.heightMap[x, z] = newHeight;

                    int vertexIndex = z * (editState.width + 1) + x;
                    if (vertexIndex < terrainData.vertices.Count)
                    {
                        terrainData.vertices[vertexIndex].y = newHeight;
                    }
                }
            }
        }

        private float GetSmoothedHeight(TerrainEditState editState, int x, int z)
        {
            float totalHeight = 0f;
            int count = 0;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx;
                    int nz = z + dz;

                    if (nx >= 0 && nx < editState.width + 1 && nz >= 0 && nz < editState.height + 1)
                    {
                        totalHeight += editState.heightMap[nx, nz];
                        count++;
                    }
                }
            }

            return count > 0 ? totalHeight / count : editState.heightMap[x, z];
        }

        private IEnumerator UpdateTerrainMesh(int terrainId)
        {
            var editState = terrainEditStates[terrainId];

            while (editState.needsMeshUpdate)
            {
                editState.needsMeshUpdate = false;

                yield return null;

                if (!editState.needsMeshUpdate)
                {
                    UpdateTerrainMeshImmediate(terrainId);
                }
            }

            editState.updateCoroutine = null;
        }

        private void UpdateTerrainMeshImmediate(int terrainId)
        {
            if (!activeTerrains.ContainsKey(terrainId) || !terrainDataCache.ContainsKey(terrainId))
                return;

            var terrainObject = activeTerrains[terrainId];
            var terrainData = terrainDataCache[terrainId];

            var meshFilter = terrainObject.GetComponent<MeshFilter>();
            var meshCollider = terrainObject.GetComponent<MeshCollider>();

            if (meshFilter != null)
            {
                Mesh newMesh = terrainData.ToMesh();
                meshFilter.mesh = newMesh;

                if (meshCollider != null)
                {
                    meshCollider.sharedMesh = null;      
                    meshCollider.sharedMesh = newMesh;
                }
            }
        }

        private void UpdateBrushVisualization()
        {
            if (!enableRealTimeEditing || brushVisualizer == null) return;

            bool showBrush = false;
            Vector3 brushPosition = Vector3.zero;

            if (useVRControls)
            {
                var raycast = GetVRControllerRaycast();
                if (raycast.collider != null && IsEditableTerrain(raycast.collider.gameObject))
                {
                    showBrush = true;
                    brushPosition = raycast.point;
                }
            }

            if (usePCControls && !showBrush)
            {
                var raycast = GetMouseRaycast();
                if (raycast.collider != null && IsEditableTerrain(raycast.collider.gameObject))
                {
                    showBrush = true;
                    brushPosition = raycast.point;
                }
            }

            brushVisualizer.SetActive(showBrush);
            if (showBrush)
            {
                brushVisualizer.transform.position = brushPosition + Vector3.up * 0.1f;
                brushVisualizer.transform.localScale = Vector3.one * brushSize;
            }
        }

        private bool IsEditableTerrain(GameObject obj)
        {
            var editComponent = obj.GetComponent<TerrainEditComponent>();
            return editComponent != null && activeTerrains.ContainsValue(obj);
        }

        private int FindTerrainAtPosition(Vector3 worldPosition)
        {
            foreach (var kvp in activeTerrains)
            {
                if (kvp.Value != null)
                {
                    var bounds = kvp.Value.GetComponent<Renderer>()?.bounds;
                    if (bounds.HasValue && bounds.Value.Contains(worldPosition))
                    {
                        return kvp.Key;
                    }
                }
            }
            return -1;
        }

        public void RemoveTerrain(int terrainId)
        {
            if (activeTerrains.ContainsKey(terrainId))
            {
                Destroy(activeTerrains[terrainId]);
                activeTerrains.Remove(terrainId);

                if (terrainEditStates.ContainsKey(terrainId))
                {
                    var editState = terrainEditStates[terrainId];
                    if (editState.updateCoroutine != null)
                    {
                        StopCoroutine(editState.updateCoroutine);
                    }
                    terrainEditStates.Remove(terrainId);
                }

                Log.Info($"[TerrainManager] Removed terrain with ID {terrainId}");
            }
        }

        public TerrainData GetTerrainData(int terrainId)
        {
            return terrainDataCache.ContainsKey(terrainId) ? terrainDataCache[terrainId] : null;
        }

        public GameObject GetActiveTerrain(int terrainId)
        {
            return activeTerrains.ContainsKey(terrainId) ? activeTerrains[terrainId] : null;
        }

        public void ClearAllTerrains()
        {
            foreach (var terrain in activeTerrains.Values)
            {
                if (terrain != null) Destroy(terrain);
            }

            foreach (var editState in terrainEditStates.Values)
            {
                if (editState.updateCoroutine != null)
                {
                    StopCoroutine(editState.updateCoroutine);
                }
            }

            activeTerrains.Clear();
            terrainDataCache.Clear();
            terrainEditStates.Clear();
            Log.Info("[TerrainManager] Cleared all terrains");
        }

        public float GetHeightAtPosition(int terrainId, Vector3 worldPosition)
        {
            if (!activeTerrains.ContainsKey(terrainId)) return 0f;

            GameObject terrainObj = activeTerrains[terrainId];
            MeshCollider collider = terrainObj.GetComponent<MeshCollider>();

            if (collider != null)
            {
                RaycastHit hit;
                Vector3 rayStart = new Vector3(worldPosition.x, worldPosition.y + 100f, worldPosition.z);

                if (collider.Raycast(new Ray(rayStart, Vector3.down), out hit, 200f))
                {
                    return hit.point.y;
                }
            }

            return 0f;
        }

        public void CreateTestTerrain()
        {
            TerrainData testTerrain = CreateTerrain(0, "TestTerrain", 50, 50);
            SpawnTerrain(0, Vector3.zero);
        }

        public void SetBrushSize(float size) => brushSize = Mathf.Clamp(size, 0.5f, 20f);
        public void SetBrushStrength(float strength) => brushStrength = Mathf.Clamp(strength, 0.1f, 10f);
        public void SetEditMode(TerrainEditMode mode) => editMode = mode;
        public TerrainEditMode GetEditMode() => editMode;
        public float GetBrushSize() => brushSize;
        public float GetBrushStrength() => brushStrength;

        private void OnDestroy()
        {
            if (brushVisualizer != null)
            {
                Destroy(brushVisualizer);
            }
        }
    }

    public class TerrainEditComponent : MonoBehaviour
    {
        public int terrainId;
        public TerrainManager manager;
    }
}
