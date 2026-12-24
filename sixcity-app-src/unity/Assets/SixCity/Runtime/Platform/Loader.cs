using UnityEngine;
using UnityEngine.AddressableAssets;

namespace SixCity.Platform
{
    /// <summary>The only thing in the first scene besides Boot: opens the city, which ships as addressable content.</summary>
    public sealed class Loader : MonoBehaviour
    {
        void Start() => Addressables.LoadSceneAsync("City");
    }
}
