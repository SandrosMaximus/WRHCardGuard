using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Footlong;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Recycler = Footlong.VendOS.RecyclR.RecyclR;

namespace WRHCardGuard
{
    [BepInPlugin(Guid, "WRH Card Guard", BuildInfo.PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Guid = "io.github.sandrosmaximus.wrhcardguard";
        private const string ProtectedMessage = "WRH card protected";
        private const string BlockedMessage = "Remove the WRH card from its storage before recycling.";

        private static Plugin instance;
        private Harmony harmony;
        private Action<VendoObjectSensor> scan;
        private Action<Recycler, List<VirtualRigidbody[]>> refresh;
        private AccessTools.FieldRef<VendoObjectSensor, Transform[]> trayVolumes;
        private AccessTools.FieldRef<Recycler, List<VirtualRigidbody>> destructionPlan;
        private AccessTools.FieldRef<Recycler, TMP_Text> contentsText;
        private bool warned;

        private void Awake()
        {
            try
            {
                var update = RequireVoidMethod(typeof(Recycler), "UpdateItems", typeof(List<VirtualRigidbody[]>));
                var recycle = RequireVoidMethod(typeof(Recycler), nameof(Recycler.DoRecycle));
                var sensorScan = RequireVoidMethod(typeof(VendoObjectSensor), "SenseObjects");
                scan = AccessTools.MethodDelegate<Action<VendoObjectSensor>>(sensorScan);
                refresh = AccessTools.MethodDelegate<Action<Recycler, List<VirtualRigidbody[]>>>(update);
                trayVolumes = AccessTools.FieldRefAccess<VendoObjectSensor, Transform[]>("_senseVolumes");
                destructionPlan = AccessTools.FieldRefAccess<Recycler, List<VirtualRigidbody>>("_bodiesToDestroy");
                contentsText = AccessTools.FieldRefAccess<Recycler, TMP_Text>("_contentsText");

                harmony = new Harmony(Guid);
                harmony.Patch(update, prefix: new HarmonyMethod(typeof(Plugin), nameof(ExcludeCards)),
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(ShowProtected)));
                harmony.Patch(recycle, prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeRecycle)));
                instance = this;
                Logger.LogInfo($"WRH Card Guard {BuildInfo.Version} ready.");
            }
            catch (Exception ex)
            {
                harmony?.UnpatchSelf();
                Logger.LogError($"WRH Card Guard disabled during setup: {ex}");
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            harmony?.UnpatchSelf();
        }

        private static MethodInfo RequireVoidMethod(Type type, string name, params Type[] parameters)
        {
            var method = AccessTools.DeclaredMethod(type, name, parameters);
            if (method?.ReturnType != typeof(void))
                throw new MissingMethodException(type.FullName, name);
            return method;
        }

        private static void ExcludeCards(ref List<VirtualRigidbody[]> __0, out bool __state)
        {
            __state = false;
            var plugin = instance;
            if (!plugin) return;

            try
            {
                var filtered = CardProtection.WithoutCards(__0, body => CardProtection.IsCard(body));
                __state = !ReferenceEquals(filtered, __0);
                __0 = filtered;
            }
            catch (Exception ex)
            {
                __0 = new List<VirtualRigidbody[]>();
                plugin.Warn(ex);
            }
        }

        private static void ShowProtected(Recycler __instance, bool __state)
        {
            if (__state && instance) instance.ShowMessage(__instance, ProtectedMessage);
        }

        private static bool BeforeRecycle(Recycler __instance)
        {
            var plugin = instance;
            if (!plugin) return true;

            try { return plugin.Prepare(__instance); }
            catch (Exception ex)
            {
                plugin.Warn(ex);
                plugin.ShowMessage(__instance, BlockedMessage);
                return false;
            }
        }

        private bool Prepare(Recycler recycler)
        {
            var vendOS = recycler.VendOS;
            var vendo = vendOS ? vendOS.Vendo : null;
            var sensor = vendo ? vendo.RecycleChuteSensor : null;
            if (!sensor) throw new InvalidOperationException("The recycler has no tray sensor.");

            Recalculate(recycler, sensor);
            var scheduled = destructionPlan(recycler);
            var packed = CardProtection.PackedCards(scheduled);
            if (packed.Count != 0)
            {
                var volume = FindTrayVolume(sensor);
                if (!volume) throw new InvalidOperationException("Could not locate the recycling tray.");

                // Remove the real cards before allowing the native recycler to destroy a container.
                for (int i = 0; i < packed.Count; i++)
                    PutInTray(packed[i], volume, i, packed.Count, scheduled);

                Recalculate(recycler, sensor);
                scheduled = destructionPlan(recycler);
                if (CardProtection.PackedCards(scheduled).Count != 0)
                    throw new InvalidOperationException("A WRH card is still stored in an item queued for recycling.");
            }

            // Do not let a stale plan destroy a card or an object sharing its root.
            foreach (var group in sensor.SensedObjects)
                foreach (var body in group)
                    if (CardProtection.IsCard(body) && CardProtection.SharesDestructionRoot(body, scheduled))
                        throw new InvalidOperationException("A WRH card is still attached to an item queued for recycling.");

            foreach (var body in scheduled)
                if (CardProtection.IsCard(body))
                    throw new InvalidOperationException("The recycler still plans to destroy a WRH card.");

            return scheduled.Count != 0;
        }

        private void Recalculate(Recycler recycler, VendoObjectSensor sensor)
        {
            Physics.SyncTransforms();
            scan(sensor);
            var sensed = sensor.SensedObjects;
            var filtered = CardProtection.WithoutCards(sensed, body => CardProtection.IsCard(body));
            refresh(recycler, filtered);
            if (!ReferenceEquals(filtered, sensed)) ShowMessage(recycler, ProtectedMessage);
        }

        private Transform FindTrayVolume(VendoObjectSensor sensor)
        {
            var player = Player.I;
            var head = player ? player.Head : null;
            var point = head ? head.position : sensor.transform.position;
            Transform nearest = null;
            float best = float.PositiveInfinity;
            foreach (var volume in trayVolumes(sensor))
            {
                if (!volume) continue;
                float distance = (volume.position - point).sqrMagnitude;
                if (distance >= best) continue;
                nearest = volume;
                best = distance;
            }

            return nearest;
        }

        private static void PutInTray(Storable storable, Transform volume, int index, int count,
                                      List<VirtualRigidbody> scheduled)
        {
            if (!storable || storable.inStorage == null || storable.IsBeingDestroyed)
                throw new InvalidOperationException("The WRH card changed storage before removal.");

            storable.inStorage.Remove(storable);
            var body = storable ? storable.virtualRigidbody : null;
            if (!body || storable.IsBeingDestroyed || storable.inStorage != null ||
                !body.gameObject.activeInHierarchy || body.IsCompound ||
                CardProtection.SharesDestructionRoot(body, scheduled))
                throw new InvalidOperationException("The WRH card could not be separated from its storage.");

            var rigidbody = body.Rigidbody;
            if (!rigidbody) throw new InvalidOperationException("The WRH card has no loose rigidbody.");

            var player = Player.I;
            var head = player ? player.Head : null;
            var playerOffset = head ? Quaternion.Inverse(volume.rotation) * (head.position - volume.position) : Vector3.forward;
            var size = volume.localScale;
            float side = playerOffset.z >= 0f ? 1f : -1f;
            float across = ((index + 0.5f) / count - 0.5f) * size.x * 0.65f;
            var nearEdge = new Vector3(across, size.y * 0.32f, side * size.z * 0.30f);
            var position = volume.position + volume.rotation * nearEdge;

            body.transform.position = position;
            rigidbody.position = position;
            if (!rigidbody.isKinematic)
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }
        }

        private void ShowMessage(Recycler recycler, string message)
        {
            var label = contentsText(recycler);
            if (label && !label.text.Contains(message))
                label.text += Environment.NewLine + message;
        }

        private void Warn(Exception ex)
        {
            if (warned) return;
            warned = true;
            Logger.LogWarning($"WRH Card Guard blocked an unsafe recycle: {ex}");
        }
    }
}
