using UnityEngine;

namespace Mothlight.Core
{
    public static class DebugTools
    {
        public static bool Available => Application.isEditor || Debug.isDebugBuild;
    }
}
