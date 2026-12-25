using UnityEngine;
namespace ChitoseDemo
{
    public sealed class DemoAssets : ScriptableObject
    {
        public GameObject busPrefab,parkingPrefab,fuelPrefab;
        public Rect parkingBuildZone=new Rect(-18.8f,-14,5,11);
        public Vector2 parkingFootprint=new Vector2(4.4f,8.2f);
    }
}
