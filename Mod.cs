using System;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.Simulation;
using Game.Tools;
using HarmonyLib;
using Unity.Entities;

namespace JunctionBlockingUI
{
    public sealed class Mod : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("JunctionBlockingUI");

        private Harmony _harmony;

        public void OnLoad(UpdateSystem update)
        {
            _harmony = new Harmony("cz.junctionblocking.ui");

            try
            {
                // Registrace systémů
                update.UpdateAt<JunctionBlockingUIState>(SystemUpdatePhase.PreTool);
                update.UpdateAt<JunctionBlockingUISystem>(SystemUpdatePhase.UIUpdate);
                update.UpdateAt<JunctionBlockingTool>(SystemUpdatePhase.ToolUpdate);

                Log.Info("JunctionBlockingUI 1.0.0 loaded.");
            }
            catch
            {
                _harmony.UnpatchAll(_harmony.Id);
                throw;
            }
        }

        public void OnDispose()
        {
            _harmony?.UnpatchAll(_harmony.Id);
            JunctionBlockingUIState.Instance = null!;
            Log.Info("JunctionBlockingUI disposed.");
        }
    }
}