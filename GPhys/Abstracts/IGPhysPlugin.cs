using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;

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