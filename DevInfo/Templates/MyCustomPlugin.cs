using GPhys.Types.Abstracts;
using UnityEngine;

public class MyCustomPlugin : IGPhysPlugin
{
    public string PluginName => "My Custom Plugin";
    public string Version => "1.0.0";

    public void Initialize(Plugin gphysInstance)
    {
    }

    public void RegisterSpawnables()
    {
        gphysInstance.RegisterCustomSpawnable("MyCustomObject", (pos, rot) =>
        {
            return myGameObject;
        });
    }
}