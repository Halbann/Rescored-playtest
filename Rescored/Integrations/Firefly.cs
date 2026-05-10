using System;
using System.Reflection;
using UnityEngine;

namespace Rescored.Integrations
{
    public static class Firefly
    {
        // Cached reflection objects.
        private static object modSettingsInstance = null;     // Firefly settings.
        private static FieldInfo configFieldValue = null;     // ConfigField.value
        private static object strengthBaseConfigField = null; // ConfigField for "strength_base"
        private static Type atmoFxModuleType = null;          // Firefly.AtmoFxModule
        private static FieldInfo lastStrengthField = null;    // AtmoFxModule.lastStrength
        private static Vessel lastActive = null;
        private static Component atmoFxModule = null;

        private static bool initialised = false;
        private static bool installed = false;
        public static bool Installed
        {
            get
            {
                if (!initialised)
                    Initialise();

                return installed;
            }
        }

        public static float FxScalar
        {
            get
            {
                if (!initialised)
                    Initialise();

                if (!installed)
                    return 0f;

                try
                {
                    float strengthBase = ReadStrengthBase();
                    if (strengthBase == 0f) // Prevent divide by zero.
                        return 0f;

                    float lastStrength = ReadLastStrength();
                    return lastStrength / strengthBase;
                }
                catch
                {
                    return 0f;
                }
            }
        }

        // --- Private readers ---

        private static float ReadStrengthBase()
        {
            if (strengthBaseConfigField == null || configFieldValue == null)
                return 0f;

            return (float)configFieldValue.GetValue(strengthBaseConfigField);
        }

        private static float ReadLastStrength()
        {
            if (lastStrengthField == null || atmoFxModuleType == null)
                return 0f;

            var vessel = FlightGlobals.ActiveVessel;
            if (vessel == null) return 0f;

            if (vessel != lastActive)
            {
                lastActive = vessel;
                atmoFxModule = vessel.gameObject.GetComponent(atmoFxModuleType);
            }

            if (atmoFxModule == null) return 0f;

            return (float)lastStrengthField.GetValue(atmoFxModule);
        }

        // --- Initialisation ---

        private static void Initialise()
        {
            initialised = true;

            try
            {
                // 1. Find the Firefly assembly
                Assembly fireflyAssembly = null;
                foreach (var candidate in AssemblyLoader.loadedAssemblies)
                {
                    if (candidate.name == "Firefly")
                    {
                        fireflyAssembly = candidate.assembly;
                        break;
                    }
                }

                if (fireflyAssembly == null) return; // Firefly not installed

                // 2. ModSettings / strength_base

                var modSettingsType = fireflyAssembly.GetType("Firefly.ModSettings");

                var instanceProperty = modSettingsType.GetProperty(
                    "I", BindingFlags.Public | BindingFlags.Static);

                modSettingsInstance = instanceProperty.GetValue(null);
                if (modSettingsInstance == null) return;

                var fieldsField = modSettingsType.GetField(
                    "fields", BindingFlags.Public | BindingFlags.Instance);

                var fieldsDict = fieldsField.GetValue(modSettingsInstance);

                var tryGetValue = fieldsDict.GetType().GetMethod("TryGetValue");

                var args = new object[] { "strength_base", null };
                if (!(bool)tryGetValue.Invoke(fieldsDict, args) || args[1] == null) return;

                strengthBaseConfigField = args[1];
                if (strengthBaseConfigField == null) throw new Exception("failed to get strength_base");

                configFieldValue = strengthBaseConfigField.GetType().GetField(
                    "value", BindingFlags.Public | BindingFlags.Instance);
                if (configFieldValue == null) throw new Exception("failed to get configFieldValue");

                // 3. AtmoFxModule / lastStrength

                atmoFxModuleType = fireflyAssembly.GetType("Firefly.AtmoFxModule");
                if (atmoFxModuleType == null) throw new Exception("failed to get configFieldValue");

                lastStrengthField = atmoFxModuleType.GetField(
                    "lastStrength", BindingFlags.NonPublic | BindingFlags.Instance);
                if (lastStrengthField == null) return;

                // 4. Installed.
                installed = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Rescored]: Firefly integration failed to initialise: {ex.Message}");
            }
        }
    }
}