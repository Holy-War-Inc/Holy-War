using UnityEngine;
using UnityEngine.AI;

namespace HolyWar.Gameplay
{
    public sealed class MatchLayout : MonoBehaviour
    {
        public NavMeshData navigation;
        public Material fighterMaterial;
        public Transform[] southSpawns, northSpawns, crossroads, flagBases;
        public GroundDamageRule groundDamage = GroundDamageRule.Fixed;
        NavMeshDataInstance instance;

        public void LoadNavigation()
        {
            if (!instance.valid) instance = NavMesh.AddNavMeshData(navigation);
        }

        void OnDisable()
        {
            if (instance.valid) instance.Remove();
        }
    }
}
