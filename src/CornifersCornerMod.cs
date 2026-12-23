using System;
using Modding;
using UnityEngine;

namespace CornifersCorner
{
    public class CornifersCornerMod : Mod
    {
        internal static CornifersCornerMod Instance { get; private set; }

        public CornifersCornerMod() : base("Cornifer's Corner")
        {
            Instance = this;
        }

        public override string GetVersion() => "0.1.0";

        public override void Initialize()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CORNIFER_DEV")))
            {
                var dev = new GameObject("CornifersCorner Dev");
                UnityEngine.Object.DontDestroyOnLoad(dev);
                dev.AddComponent<DevDriver>();
            }
        }
    }
}
