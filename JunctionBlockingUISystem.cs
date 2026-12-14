using System;
using Colossal.UI.Binding;
using Game;
using Game.UI;
using Unity.Entities;

namespace JunctionBlockingUI
{
    public sealed class JunctionBlockingUISystem : UISystemBase
    {
        private const string Group = "JunctionBlockingUI_v4";

        public override GameMode gameMode => GameMode.Game;

        private JunctionBlockingUIState State
        {
            get
            {
                var state = JunctionBlockingUIState.Instance;
                if (state == null || state.World != World || !state.Ready)
                {
                    return null;
                }
                return state;
            }
        }

        protected override void OnCreate()
        {
            base.OnCreate();

            // Value bindings
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "ready", () => State != null));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "open", () => State?.Open ?? false));
            AddUpdateBinding(new GetterValueBinding<int>(Group, "toolMode", () => (int)(State?.CurrentToolMode ?? JunctionBlockingUIState.ToolMode.Off)));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "globalAllowBlocking", () => State?.GetGlobalAllowBlocking() ?? true));

            // Trigger bindings - no parameters
            AddBinding(new TriggerBinding(Group, "togglePanel", () =>
            {
                Request(() => State?.TogglePanel());
            }));

            AddBinding(new TriggerBinding(Group, "refreshJunctions", () =>
            {
                Request(() => State?.RefreshJunctionCache());
            }));

            AddBinding(new TriggerBinding(Group, "clearSelection", () =>
            {
                Request(() => State?.ClearSelection());
            }));

            // Trigger bindings - with parameters (generic versions)
            AddBinding(new TriggerBinding<int>(Group, "setToolMode", (int mode) =>
            {
                Request(() => { if (State != null) State.CurrentToolMode = (JunctionBlockingUIState.ToolMode)mode; });
            }));

            AddBinding(new TriggerBinding<bool>(Group, "setGlobalAllowBlocking", (bool allow) =>
            {
                Request(() => State?.SetGlobalAllowBlocking(allow));
            }));

            AddBinding(new TriggerBinding<int, int>(Group, "selectJunction", (int index, int version) =>
            {
                Request(() => State?.SelectJunction(new Entity { Index = index, Version = version }));
            }));

            AddBinding(new TriggerBinding<int, int, int>(Group, "setJunctionMode", (int index, int version, int mode) =>
            {
                Request(() => State?.SetJunctionMode(new Entity { Index = index, Version = version }, (JunctionBlockMode)mode));
            }));

            Mod.Log.Info("JunctionBlockingUISystem: Toolbar controls registered.");
        }

        private void Request(Action action)
        {
            var state = State;
            if (state == null) return;
            state.Queue(action);
        }
    }
}