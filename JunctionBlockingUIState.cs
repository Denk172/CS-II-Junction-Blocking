using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Logging;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Net;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace JunctionBlockingUI
{
    /// <summary>
    /// Centrální stav pro JunctionBlocking UI – správa nastavení křižovatek.
    /// </summary>
    public sealed class JunctionBlockingUIState : GameSystemBase
    {
        public static JunctionBlockingUIState Instance { get; internal set; }

        internal static readonly ILog Log = LogManager.GetLogger("JunctionBlockingUI");

        // Entity queries
        private EntityQuery _junctionQuery;
        private EntityQuery _laneQuery;

        // Cache pro UI
        private List<JunctionData> _cachedJunctions = new();
        private bool _cacheDirty = true;

        // Reflection na původní JunctionBlocking.ModState
        private System.Reflection.FieldInfo _allowAllJunctionsField;
        private System.Type _blockOverrideType;

        // Tool mode
        public enum ToolMode
        {
            Off = 0,
            Select = 1
        }
        public ToolMode CurrentToolMode { get; set; } = ToolMode.Off;

        // Vybraná křižovatka
        public Entity SelectedJunction { get; set; } = Entity.Null;

        // UI stav
        public bool Ready { get; private set; }
        public bool Open { get; set; }

        // Fronta příkazů pro thread-safe volání z UI
        private readonly Queue<Action> _commandQueue = new();
        private readonly object _queueLock = new();

        protected override void OnCreate()
        {
            base.OnCreate();
            Instance = this;

            // Query pro všechny křižovatky (NetNode s EdgeLane)
            _junctionQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new ComponentType[]
                {
                    ComponentType.ReadOnly<Game.Net.Node>(),
                },
                Any = new ComponentType[]
                {
                    ComponentType.ReadOnly<EdgeLane>(),
                    ComponentType.ReadOnly<Road>(),
                },
                None = new ComponentType[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                }
            });

            // Query pro lanes
            _laneQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new ComponentType[]
                {
                    ComponentType.ReadOnly<Game.Net.Lane>(),
                },
                Any = new ComponentType[]
                {
                    ComponentType.ReadOnly<CarLane>(),
                    ComponentType.ReadOnly<Road>(),
                },
                None = new ComponentType[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<MasterLane>(),
                }
            });

            // Nastav reflection
            SetupReflection();

            Log.Info("JunctionBlockingUIState created");
        }

        private void SetupReflection()
        {
            try
            {
                var asm = System.Reflection.Assembly.Load("JunctionBlocking");
                var modStateType = asm.GetType("JunctionBlocking.ModState");
                if (modStateType != null)
                {
                    _allowAllJunctionsField = modStateType.GetField("AllowAllJunctions",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    
                    _blockOverrideType = asm.GetType("JunctionBlocking.BlockOverride");
                    
                    if (_allowAllJunctionsField != null && _blockOverrideType != null)
                    {
                        Log.Info("JunctionBlocking reflection OK");
                    }
                    else
                    {
                        Log.Warn($"Reflection partial: AllowAllJunctions={_allowAllJunctionsField != null}, BlockOverride={_blockOverrideType != null}");
                    }
                }
                else
                {
                    Log.Warn("JunctionBlocking.ModState type not found");
                }
            }
            catch (System.Exception ex)
            {
                Log.Warn($"Reflection setup failed: {ex.Message}");
            }
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            Ready = mode.IsGame();
            _cacheDirty = true;
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            Ready = false;
            _cacheDirty = true;
        }

        protected override void OnUpdate()
        {
            if (!Ready) return;

            // Keyboard shortcut: Ctrl+Alt+J to toggle panel (like WireTransit's Ctrl+Alt+T)
            var current = UnityEngine.InputSystem.Keyboard.current;
            if (current != null && !Game.Input.InputManager.instance.hasInputFieldFocus && 
                current.ctrlKey.isPressed && current.altKey.isPressed && current.jKey.wasPressedThisFrame)
            {
                TogglePanel();
            }

            // Zpracuj frontu příkazů z UI
            ProcessCommands();

            // Sync BlockOverride na lanes podle nastavení křižovatek
            SyncBlockOverrideToLanes();

            // Aktualizuj cache při otevřeném UI
            if (Open && _cacheDirty)
            {
                RefreshJunctionCache();
            }
        }

        public void Queue(Action action)
        {
            lock (_queueLock)
            {
                _commandQueue.Enqueue(action);
            }
        }

        private void ProcessCommands()
        {
            Action action;
            lock (_queueLock)
            {
                while (_commandQueue.Count > 0)
                {
                    action = _commandQueue.Dequeue();
                    try { action(); }
                    catch (Exception ex) { Log.Error($"Command error: {ex}"); }
                }
            }
        }

        /// <summary>
        /// Synchronizuje nastavení křižovatek na BlockOverride komponenty na lanes.
        /// </summary>
        private void SyncBlockOverrideToLanes()
        {
            if (_blockOverrideType == null) return;

            var laneEntities = _laneQuery.ToEntityArray(Allocator.Temp);
            var blockOverrideComponentType = ComponentType.ReadWrite(_blockOverrideType);

            foreach (var lane in laneEntities)
            {
                if (lane == Entity.Null) continue;

                // Najdi křižovatku pro tuto lane
                Entity junction = FindJunctionForLane(lane);
                if (junction == Entity.Null) continue;

                // Získej efektivní nastavení
                bool shouldAllow = GetEffectiveAllowBlocking(junction);

                // Nastav/odeber BlockOverride
                bool hasOverride = EntityManager.HasComponent(lane, blockOverrideComponentType);
                if (shouldAllow && !hasOverride)
                {
                    EntityManager.AddComponent(lane, blockOverrideComponentType);
                }
                else if (!shouldAllow && hasOverride)
                {
                    EntityManager.RemoveComponent(lane, blockOverrideComponentType);
                }
            }

            laneEntities.Dispose();
        }

        private Entity FindJunctionForLane(Entity lane)
        {
            // Prozatím vracíme null - implementace se dodá později
            // TODO: Implementovat správné hledání křižovatky pro lane
            return Entity.Null;
        }

        /// <summary>
        /// Získá globální nastavení z původního JunctionBlocking modu
        /// </summary>
        public bool GetGlobalAllowBlocking()
        {
            if (_allowAllJunctionsField != null)
            {
                return (bool)_allowAllJunctionsField.GetValue(null);
            }
            return true;
        }

        /// <summary>
        /// Nastaví globální nastavení v původním JunctionBlocking modu
        /// </summary>
        public void SetGlobalAllowBlocking(bool value)
        {
            if (_allowAllJunctionsField != null)
            {
                _allowAllJunctionsField.SetValue(null, value);
                Log.Info($"Global AllowBlocking set to {value}");
                _cacheDirty = true;
            }
        }

        /// <summary>
        /// Získá efektivní režim pro křižovatku
        /// </summary>
        public JunctionBlockMode GetEffectiveMode(Entity junction)
        {
            if (EntityManager.HasComponent<JunctionBlockSettings>(junction))
            {
                var settings = EntityManager.GetComponentData<JunctionBlockSettings>(junction);
                return (JunctionBlockMode)settings.Mode;
            }
            return JunctionBlockMode.Global;
        }

        /// <summary>
        /// Získá efektivní hodnotu AllowBlocking pro křižovatku
        /// </summary>
        public bool GetEffectiveAllowBlocking(Entity junction)
        {
            var mode = GetEffectiveMode(junction);
            if (mode == JunctionBlockMode.Global)
            {
                return GetGlobalAllowBlocking();
            }
            return mode == JunctionBlockMode.Allow;
        }

        /// <summary>
        /// Nastaví lokální režim pro křižovatku
        /// </summary>
        public void SetJunctionMode(Entity junction, JunctionBlockMode mode)
        {
            if (mode == JunctionBlockMode.Global)
            {
                if (EntityManager.HasComponent<JunctionBlockSettings>(junction))
                {
                    EntityManager.RemoveComponent<JunctionBlockSettings>(junction);
                }
            }
            else
            {
                var settings = new JunctionBlockSettings
                {
                    Mode = (byte)mode,
                    Priority = 0
                };
                EntityManager.SetComponentData(junction, settings);
            }
            _cacheDirty = true;
            Log.Info($"Junction {junction} mode set to {mode}");
        }

        /// <summary>
        /// Obnoví cache křižovatek pro UI
        /// </summary>
        public void RefreshJunctionCache()
        {
            _cachedJunctions.Clear();

            using (var nodes = _junctionQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (var node in nodes)
                {
                    if (node == Entity.Null) continue;

                    if (EntityManager.HasComponent<Game.Net.Node>(node))
                    {
                        var nodeData = EntityManager.GetComponentData<Game.Net.Node>(node);
                        string name = GetJunctionName(node);

                        _cachedJunctions.Add(new JunctionData
                        {
                            Entity = node,
                            Name = name,
                            Position = nodeData.m_Position,
                            Mode = GetEffectiveMode(node),
                            AllowBlocking = GetEffectiveAllowBlocking(node)
                        });
                    }
                }
            }

            _cachedJunctions.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.Ordinal));
            _cacheDirty = false;
        }

        private string GetJunctionName(Entity junction)
        {
            var names = new List<string>();
            
            if (EntityManager.HasBuffer<ConnectedEdge>(junction))
            {
                var edges = EntityManager.GetBuffer<ConnectedEdge>(junction, true);
                for (int i = 0; i < edges.Length; i++)
                {
                    names.Add($"Edge:{edges[i].m_Edge.Index}");
                    if (names.Count >= 3) break;
                }
            }
            
            if (names.Count > 0)
                return string.Join(" × ", names);
            
            return $"Junction {junction.Index}:{junction.Version}";
        }

        public IReadOnlyList<JunctionData> GetJunctions()
        {
            if (_cacheDirty) RefreshJunctionCache();
            return _cachedJunctions;
        }

        public void SelectJunction(Entity junction)
        {
            SelectedJunction = junction;
            _cacheDirty = true;
        }

        public void ClearSelection()
        {
            SelectedJunction = Entity.Null;
        }

        public void TogglePanel()
        {
            Open = !Open;
        }
    }

    /// <summary>
    /// Data jedné křižovatky pro UI
    /// </summary>
    public struct JunctionData
    {
        public Entity Entity;
        public string Name;
        public Unity.Mathematics.float3 Position;
        public JunctionBlockMode Mode;
        public bool AllowBlocking;
    }
}