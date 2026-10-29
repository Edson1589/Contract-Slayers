using System;
using System.Threading.Tasks;
using Fusion;

namespace ContractSlayers
{
    public sealed class TrialSceneManager : NetworkSceneManagerDefault
    {
        protected override GetAddressableScenesResult GetAddressableScenes()
        {
            // shortcut: the trial uses build-index scenes, restore discovery when Addressables scenes are configured.
            return new GetAddressableScenesResult { Task = Task.FromResult(Array.Empty<string>()) };
        }
    }
}
