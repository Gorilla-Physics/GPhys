using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Abstracts;

namespace GPhys.Abstracts
{
    public interface IGPhysPlugin
    {
        string PluginName { get; }
        string Version { get; }

        void Initialize(Plugin gphysInstance);

        void RegisterSpawnables();

        void OnGUI();

        void Update();

        void Cleanup();
    }
}