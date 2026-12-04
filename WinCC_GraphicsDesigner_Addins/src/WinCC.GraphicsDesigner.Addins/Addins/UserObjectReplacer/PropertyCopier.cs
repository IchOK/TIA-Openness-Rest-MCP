using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Security;
using GRAFEXELib;

namespace WinCC.GraphicsDesigner.Addins.UserObjectReplacer
{
    internal static class PropertyCopier
    {
        public static List<string> Copy(Application application, HMIObject source, HMIObject target, IList<int> languageIds, bool keepLibrarySize)
        {
            List<string> warnings = new List<string>();
            object left = ReadGeometry(source, "Left", warnings);
            object top = ReadGeometry(source, "Top", warnings);
            object width = ReadGeometry(source, "Width", warnings);
            object height = ReadGeometry(source, "Height", warnings);
            object layer = ReadGeometry(source, "Layer", warnings);

            int originalLanguage = 0;
            bool restoreLanguage = false;
            try
            {
                originalLanguage = application.CurrentDataLanguage;
                restoreLanguage = true;
            }
            catch (Exception exception)
            {
                warnings.Add("Datensprache: " + exception.Message);
            }

            List<int> languages = LanguageIds(languageIds, originalLanguage, warnings);
            CopyTooltipTexts(source, target, languages, warnings);

            try
            {
                for (int i = 0; i < languages.Count; i++)
                {
                    if (restoreLanguage)
                    {
                        try
                        {
                            application.CurrentDataLanguage = languages[i];
                        }
                        catch (Exception exception)
                        {
                            warnings.Add("Datensprache " + languages[i] + ": " + exception.Message);
                        }
                    }

                    CopyPropertyValues(source, target, warnings, i == 0, keepLibrarySize);
                }
            }
            finally
            {
                if (restoreLanguage)
                {
                    try
                    {
                        application.CurrentDataLanguage = originalLanguage;
                    }
                    catch (Exception exception)
                    {
                        warnings.Add("Datensprache zurücksetzen: " + exception.Message);
                    }
                }
            }

            CopyPropertyDynamics(source, target, warnings, keepLibrarySize);
            HMIEvents sourceEvents = null;
            HMIEvents targetEvents = null;
            try
            {
                sourceEvents = source.Events;
                targetEvents = target.Events;
                CopyEvents(sourceEvents, targetEvents, "Objekt", warnings);
            }
            catch (Exception exception)
            {
                warnings.Add("Objektereignisse: " + exception.Message);
            }
            finally
            {
                ComValues.Release(sourceEvents);
                ComValues.Release(targetEvents);
            }
            CopyUserData(source, target, warnings);

            WriteGeometry(target, "Left", left, warnings);
            WriteGeometry(target, "Top", top, warnings);
            if (!keepLibrarySize)
            {
                WriteGeometry(target, "Width", width, warnings);
                WriteGeometry(target, "Height", height, warnings);
            }

            WriteGeometry(target, "Layer", layer, warnings);
            return warnings;
        }

        private static void CopyPropertyValues(HMIObject source, HMIObject target, List<string> warnings, bool reportMissing, bool keepLibrarySize)
        {
            Dictionary<string, HMIProperty> sourceMap = null;
            Dictionary<string, HMIProperty> targetMap = null;
            try
            {
                sourceMap = MapProperties(source, warnings);
                targetMap = MapProperties(target, warnings);
                foreach (KeyValuePair<string, HMIProperty> entry in sourceMap)
                {
                    if (KeepLibraryProperty(entry.Key, keepLibrarySize))
                        continue;

                    HMIProperty targetProperty;
                    if (!targetMap.TryGetValue(entry.Key, out targetProperty))
                    {
                        if (reportMissing)
                            warnings.Add("Eigenschaft " + entry.Key + " fehlt am Bibliotheksobjekt.");
                        continue;
                    }

                    try
                    {
                        if (targetProperty.DynamicStateType != HMIDynamicStateType.hmiDynamicStateTypeNoDynamic)
                            targetProperty.DeleteDynamic();
                    }
                    catch (Exception)
                    {
                    }

                    try
                    {
                        targetProperty.value = entry.Value.value;
                    }
                    catch (Exception exception)
                    {
                        warnings.Add("Eigenschaft " + entry.Key + ": " + exception.Message);
                    }
                }
            }
            finally
            {
                ReleaseProperties(sourceMap);
                ReleaseProperties(targetMap);
            }
        }

        private static void CopyPropertyDynamics(HMIObject source, HMIObject target, List<string> warnings, bool keepLibrarySize)
        {
            Dictionary<string, HMIProperty> sourceMap = null;
            Dictionary<string, HMIProperty> targetMap = null;
            try
            {
                sourceMap = MapProperties(source, warnings);
                targetMap = MapProperties(target, warnings);
                foreach (KeyValuePair<string, HMIProperty> entry in sourceMap)
                {
                    if (KeepLibraryProperty(entry.Key, keepLibrarySize))
                        continue;

                    HMIProperty targetProperty;
                    if (!targetMap.TryGetValue(entry.Key, out targetProperty))
                        continue;

                    CopyDynamic(entry.Value, targetProperty, warnings);
                    HMIEvents sourceEvents = null;
                    HMIEvents targetEvents = null;
                    try
                    {
                        sourceEvents = entry.Value.Events;
                        targetEvents = targetProperty.Events;
                        CopyEvents(sourceEvents, targetEvents, entry.Key, warnings);
                    }
                    catch (Exception exception)
                    {
                        warnings.Add("Eigenschaft " + entry.Key + " Ereignisse: " + exception.Message);
                    }
                    finally
                    {
                        ComValues.Release(sourceEvents);
                        ComValues.Release(targetEvents);
                    }
                }
            }
            finally
            {
                ReleaseProperties(sourceMap);
                ReleaseProperties(targetMap);
            }
        }

        private static bool KeepLibraryProperty(string name, bool keepLibrarySize)
        {
            if (string.Equals(name, "ObjectName", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "TopCtrlType", StringComparison.OrdinalIgnoreCase))
                return true;

            if (!keepLibrarySize)
                return false;

            return string.Equals(name, "Width", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Height", StringComparison.OrdinalIgnoreCase);
        }

        private static void CopyDynamic(HMIProperty source, HMIProperty target, List<string> warnings)
        {
            HMIDynamicStateType state;
            try
            {
                state = source.DynamicStateType;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + SafePropertyName(source) + " Dynamik: " + exception.Message);
                return;
            }

            if (state == HMIDynamicStateType.hmiDynamicStateTypeNoDynamic)
                return;

            try
            {
                if (state == HMIDynamicStateType.hmiDynamicStateTypeVariableDirect)
                    CopyVariableDynamic(source, target, HMIDynamicCreationType.hmiDynamicCreationTypeVariableDirect, warnings);
                else if (state == HMIDynamicStateType.hmiDynamicStateTypeVariableIndirect)
                    CopyVariableDynamic(source, target, HMIDynamicCreationType.hmiDynamicCreationTypeVariableIndirect, warnings);
                else if (state == HMIDynamicStateType.hmiDynamicStateTypeScript)
                    CopyScriptDynamic(source, target, warnings);
                else if (state == HMIDynamicStateType.hmiDynamicStateTypeDynamicDialog)
                    CopyDynamicDialog(source, target, warnings);
                else if (state == HMIDynamicStateType.hmiDynamicStateTypeAnimation)
                    warnings.Add("Eigenschaft " + source.Name + ": Animation wird nicht kopiert.");
                else
                    warnings.Add("Eigenschaft " + source.Name + ": Dynamiktyp wird nicht kopiert.");
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + SafePropertyName(source) + " Dynamik: " + exception.Message);
            }
        }

        private static void CopyVariableDynamic(
            HMIProperty source,
            HMIProperty target,
            HMIDynamicCreationType creation,
            List<string> warnings)
        {
            HMIVariableTrigger trigger = (HMIVariableTrigger)source.Dynamic;
            string varName = trigger.VarName ?? string.Empty;
            HMIActionDynamic created = target.CreateDynamic(creation, varName);
            HMIVariableTrigger createdTrigger = (HMIVariableTrigger)created;
            try
            {
                createdTrigger.CycleType = trigger.CycleType;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + source.Name + " Zyklus: " + exception.Message);
            }
        }

        private static void CopyScriptDynamic(HMIProperty source, HMIProperty target, List<string> warnings)
        {
            HMIScriptInfo script = (HMIScriptInfo)source.Dynamic;
            HMIDynamicCreationType creation = script.ScriptType == HMIScriptType.hmiScriptTypeVBScript
                ? HMIDynamicCreationType.hmiDynamicCreationTypeVBScript
                : HMIDynamicCreationType.hmiDynamicCreationTypeCScript;
            HMIActionDynamic created = target.CreateDynamic(creation, script.SourceCode ?? string.Empty);
            HMIScriptInfo createdScript = (HMIScriptInfo)created;
            CopyTrigger(script.Trigger, createdScript.Trigger, source.Name, warnings);
        }

        private static void CopyDynamicDialog(HMIProperty source, HMIProperty target, List<string> warnings)
        {
            HMIDynamicDialog dialog = (HMIDynamicDialog)source.Dynamic;
            HMIActionDynamic created = target.CreateDynamicDialog(dialog.SourceCode ?? string.Empty, (int)dialog.ResultType);
            HMIDynamicDialog createdDialog = (HMIDynamicDialog)created;
            CopyTrigger(dialog.Trigger, createdDialog.Trigger, source.Name, warnings);
            CopyDialogDetails(dialog, createdDialog, source.Name, warnings);
        }

        private static void CopyDialogDetails(HMIDynamicDialog source, HMIDynamicDialog target, string name, List<string> warnings)
        {
            try
            {
                target.VariableStateChecked = source.VariableStateChecked;
                target.QualityCodeStateChecked = source.QualityCodeStateChecked;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Dialogstatus: " + exception.Message);
            }

            try
            {
                ClearAnalogResults(target);
                int count = source.AnalogResultInfos.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIAnalogResultInfo info = null;
                    try
                    {
                        info = source.AnalogResultInfos[i];
                        target.AnalogResultInfos.Add(info.RangeTo, info.value);
                    }
                    finally
                    {
                        ComValues.Release(info);
                    }
                }

                target.AnalogResultInfos.ElseCase = source.AnalogResultInfos.ElseCase;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Analogergebnis: " + exception.Message);
            }

            try
            {
                target.BinaryResultInfo.PositiveValue = source.BinaryResultInfo.PositiveValue;
                target.BinaryResultInfo.NegativeValue = source.BinaryResultInfo.NegativeValue;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Binärergebnis: " + exception.Message);
            }

            try
            {
                target.BitResultInfo.BitNumber = source.BitResultInfo.BitNumber;
                target.BitResultInfo.BitSetValue = source.BitResultInfo.BitSetValue;
                target.BitResultInfo.BitNotSetValue = source.BitResultInfo.BitNotSetValue;
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Bitergebnis: " + exception.Message);
            }

            CopyVariableStates(source.VariableStateValues, target.VariableStateValues, name, warnings);
            CopyQualityStates(source.QualityCodeStateValues, target.QualityCodeStateValues, name, warnings);
        }

        private static void ClearAnalogResults(HMIDynamicDialog dialog)
        {
            List<HMIAnalogResultInfo> existing = new List<HMIAnalogResultInfo>();
            try
            {
                int count = dialog.AnalogResultInfos.Count;
                for (int i = 1; i <= count; i++)
                    existing.Add(dialog.AnalogResultInfos[i]);
                for (int i = 0; i < existing.Count; i++)
                {
                    try
                    {
                        existing[i].Delete();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            finally
            {
                for (int i = 0; i < existing.Count; i++)
                    ComValues.Release(existing[i]);
            }
        }

        private static void CopyVariableStates(
            HMIVariableStateValues source,
            HMIVariableStateValues target,
            string name,
            List<string> warnings)
        {
            try
            {
                int count = source.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIVariableStateValue from = null;
                    HMIVariableStateValue to = null;
                    try
                    {
                        from = source[i];
                        to = FindVariableState(target, from.VarName, i);
                        if (to == null)
                        {
                            warnings.Add("Eigenschaft " + name + " Variablenstatus " + from.VarName + " fehlt am Ziel.");
                            continue;
                        }

                        to.VALUE_NOT_ESTABLISHED = from.VALUE_NOT_ESTABLISHED;
                        to.VALUE_HANDSHAKE_ERROR = from.VALUE_HANDSHAKE_ERROR;
                        to.VALUE_HARDWARE_ERROR = from.VALUE_HARDWARE_ERROR;
                        to.VALUE_MAX_LIMIT = from.VALUE_MAX_LIMIT;
                        to.VALUE_MIN_LIMIT = from.VALUE_MIN_LIMIT;
                        to.VALUE_MAX_RANGE = from.VALUE_MAX_RANGE;
                        to.VALUE_MIN_RANGE = from.VALUE_MIN_RANGE;
                        to.VALUE_CONVERSION_ERROR = from.VALUE_CONVERSION_ERROR;
                        to.VALUE_STARTUP_VALUE = from.VALUE_STARTUP_VALUE;
                        to.VALUE_ADDRESS_ERROR = from.VALUE_ADDRESS_ERROR;
                        to.VALUE_INVALID_KEY = from.VALUE_INVALID_KEY;
                        to.VALUE_ACCESS_FAULT = from.VALUE_ACCESS_FAULT;
                        to.VALUE_TIMEOUT = from.VALUE_TIMEOUT;
                        to.VALUE_SERVERDOWN = from.VALUE_SERVERDOWN;
                    }
                    finally
                    {
                        ComValues.Release(to);
                        ComValues.Release(from);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Variablenstatus: " + exception.Message);
            }
        }

        private static HMIVariableStateValue FindVariableState(HMIVariableStateValues values, string varName, int index)
        {
            int count = values.Count;
            HMIVariableStateValue match = null;
            for (int i = 1; i <= count; i++)
            {
                HMIVariableStateValue item = null;
                bool keep = false;
                try
                {
                    item = values[i];
                    if (match == null && string.Equals(item.VarName, varName, StringComparison.OrdinalIgnoreCase))
                    {
                        match = item;
                        keep = true;
                    }
                }
                finally
                {
                    if (!keep)
                        ComValues.Release(item);
                }
            }

            if (match != null)
                return match;
            if (index >= 1 && index <= count)
                return values[index];
            return null;
        }

        private static void CopyQualityStates(
            HMIQualityCodeStateValues source,
            HMIQualityCodeStateValues target,
            string name,
            List<string> warnings)
        {
            try
            {
                int count = source.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIQualityCodeStateValue from = null;
                    HMIQualityCodeStateValue to = null;
                    try
                    {
                        from = source[i];
                        to = FindQualityState(target, from.VarName, i);
                        if (to == null)
                        {
                            warnings.Add("Eigenschaft " + name + " Qualitätscode " + from.VarName + " fehlt am Ziel.");
                            continue;
                        }

                        to.VALUE_BAD_NONSPECIFIC = from.VALUE_BAD_NONSPECIFIC;
                        to.VALUE_BAD_CONFERROR = from.VALUE_BAD_CONFERROR;
                        to.VALUE_BAD_NOTCONNECTED = from.VALUE_BAD_NOTCONNECTED;
                        to.VALUE_BAD_DEVICE = from.VALUE_BAD_DEVICE;
                        to.VALUE_BAD_COMMLUV = from.VALUE_BAD_COMMLUV;
                        to.VALUE_BAD_COMMNUV = from.VALUE_BAD_COMMNUV;
                        to.VALUE_BAD_OUTOFSERV = from.VALUE_BAD_OUTOFSERV;
                        to.VALUE_BAD_PROCRELSUB = from.VALUE_BAD_PROCRELSUB;
                        to.VALUE_BAD_PROCRELNOM = from.VALUE_BAD_PROCRELNOM;
                        to.VALUE_BAD_MISCSTATES = from.VALUE_BAD_MISCSTATES;
                        to.VALUE_UNCERT_NONSPECIFIC = from.VALUE_UNCERT_NONSPECIFIC;
                        to.VALUE_UNCERT_LUV = from.VALUE_UNCERT_LUV;
                        to.VALUE_UNCERT_SUBSTSET = from.VALUE_UNCERT_SUBSTSET;
                        to.VALUE_UNCERT_INITVAL = from.VALUE_UNCERT_INITVAL;
                        to.VALUE_UNCERT_ENGVONLIM = from.VALUE_UNCERT_ENGVONLIM;
                        to.VALUE_UNCERT_ENGVLOWLIM = from.VALUE_UNCERT_ENGVLOWLIM;
                        to.VALUE_UNCERT_ENGVHIGHLIM = from.VALUE_UNCERT_ENGVHIGHLIM;
                        to.VALUE_UNCERT_SIMVAL = from.VALUE_UNCERT_SIMVAL;
                        to.VALUE_UNCERT_MAINTDEM = from.VALUE_UNCERT_MAINTDEM;
                        to.VALUE_UNCERT_PROCRELNOM = from.VALUE_UNCERT_PROCRELNOM;
                        to.VALUE_UNCERT_MISCSTATES = from.VALUE_UNCERT_MISCSTATES;
                        to.VALUE_HIGHLIMITED = from.VALUE_HIGHLIMITED;
                        to.VALUE_LOWLIMITED = from.VALUE_LOWLIMITED;
                    }
                    finally
                    {
                        ComValues.Release(to);
                        ComValues.Release(from);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaft " + name + " Qualitätscode: " + exception.Message);
            }
        }

        private static HMIQualityCodeStateValue FindQualityState(HMIQualityCodeStateValues values, string varName, int index)
        {
            int count = values.Count;
            HMIQualityCodeStateValue match = null;
            for (int i = 1; i <= count; i++)
            {
                HMIQualityCodeStateValue item = null;
                bool keep = false;
                try
                {
                    item = values[i];
                    if (match == null && string.Equals(item.VarName, varName, StringComparison.OrdinalIgnoreCase))
                    {
                        match = item;
                        keep = true;
                    }
                }
                finally
                {
                    if (!keep)
                        ComValues.Release(item);
                }
            }

            if (match != null)
                return match;
            if (index >= 1 && index <= count)
                return values[index];
            return null;
        }

        private static void CopyEvents(HMIEvents sourceEvents, HMIEvents targetEvents, string owner, List<string> warnings)
        {
            if (sourceEvents == null || targetEvents == null)
                return;

            int count;
            try
            {
                count = sourceEvents.Count;
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Ereignisse: " + exception.Message);
                return;
            }

            for (int i = 1; i <= count; i++)
            {
                HMIEvent sourceEvent = null;
                HMIEvent targetEvent = null;
                try
                {
                    try
                    {
                        sourceEvent = sourceEvents[i];
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    string eventName = string.Empty;
                    try
                    {
                        eventName = sourceEvent.EventName ?? string.Empty;
                    }
                    catch (Exception)
                    {
                        eventName = string.Empty;
                    }

                    targetEvent = FindEvent(targetEvents, eventName);
                    if (targetEvent == null)
                    {
                        if (HasActions(sourceEvent))
                            warnings.Add(owner + " Ereignis " + eventName + " fehlt am Ziel.");
                        continue;
                    }

                    try
                    {
                        ClearActions(targetEvent);
                        CopyActions(sourceEvent, targetEvent, owner + "." + eventName, warnings);
                    }
                    catch (Exception exception)
                    {
                        warnings.Add(owner + " Ereignis " + eventName + ": " + exception.Message);
                    }
                }
                finally
                {
                    ComValues.Release(targetEvent);
                    ComValues.Release(sourceEvent);
                }
            }
        }

        private static bool HasActions(HMIEvent sourceEvent)
        {
            try
            {
                return sourceEvent.Actions.Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static HMIEvent FindEvent(HMIEvents events, string eventName)
        {
            int count;
            try
            {
                count = events.Count;
            }
            catch (Exception)
            {
                return null;
            }

            HMIEvent match = null;
            for (int i = 1; i <= count; i++)
            {
                HMIEvent item = null;
                bool keep = false;
                try
                {
                    item = events[i];
                    if (match == null && string.Equals(item.EventName, eventName, StringComparison.OrdinalIgnoreCase))
                    {
                        match = item;
                        keep = true;
                    }
                }
                catch (Exception)
                {
                }
                finally
                {
                    if (!keep)
                        ComValues.Release(item);
                }
            }

            return match;
        }

        private static void ClearActions(HMIEvent targetEvent)
        {
            List<HMIActionDynamic> actions = new List<HMIActionDynamic>();
            int count = targetEvent.Actions.Count;
            for (int i = 1; i <= count; i++)
                actions.Add(targetEvent.Actions[i]);
            for (int i = 0; i < actions.Count; i++)
            {
                try
                {
                    actions[i].Delete();
                }
                catch (Exception)
                {
                }
            }
        }

        private static void CopyActions(HMIEvent sourceEvent, HMIEvent targetEvent, string owner, List<string> warnings)
        {
            int count = sourceEvent.Actions.Count;
            for (int i = 1; i <= count; i++)
            {
                HMIActionDynamic action = sourceEvent.Actions[i];
                if (action.ActionType == HMIActionType.hmiActionTypeScript)
                {
                    HMIScriptInfo script = (HMIScriptInfo)action;
                    HMIActionCreationType creation = script.ScriptType == HMIScriptType.hmiScriptTypeVBScript
                        ? HMIActionCreationType.hmiActionCreationTypeVBScript
                        : HMIActionCreationType.hmiActionCreationTypeCScript;
                    HMIActionDynamic created = targetEvent.Actions.AddAction(creation);
                    HMIScriptInfo createdScript = (HMIScriptInfo)created;
                    createdScript.SourceCode = script.SourceCode ?? string.Empty;
                    CopyTrigger(script.Trigger, createdScript.Trigger, owner, warnings);
                }
                else if (action.ActionType == HMIActionType.hmiActionTypeDirectConnection)
                {
                    HMIDirectConnection sourceConnection = (HMIDirectConnection)action;
                    HMIActionDynamic created = targetEvent.Actions.AddAction(HMIActionCreationType.hmiActionCreationTypeDirectConnection);
                    HMIDirectConnection targetConnection = (HMIDirectConnection)created;
                    CopySourceLink(sourceConnection.SourceLink, targetConnection.SourceLink, owner, warnings);
                    CopyDestLink(sourceConnection.DestinationLink, targetConnection.DestinationLink, owner, warnings);
                }
            }
        }

        private static void CopyTrigger(HMITrigger source, HMITrigger target, string owner, List<string> warnings)
        {
            if (source == null || target == null)
                return;

            HMITriggerType triggerType = HMITriggerType.hmiTriggerTypeUnknown;
            try
            {
                triggerType = source.Type;
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Trigger-Typ: " + exception.Message);
            }

            if (triggerType == HMITriggerType.hmiTriggerTypeAnimationCycle)
                CopyAnimationCycle(source, target, owner, warnings);
            else
            {
                try
                {
                    target.CycleType = source.CycleType;
                }
                catch (Exception exception)
                {
                    warnings.Add(owner + " Trigger-Zyklus: " + exception.Message);
                }
            }

            try
            {
                int count = source.VariableTriggers.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIVariableTrigger variable = null;
                    try
                    {
                        variable = source.VariableTriggers[i];
                        target.VariableTriggers.Add(variable.VarName ?? string.Empty, variable.CycleType);
                    }
                    finally
                    {
                        ComValues.Release(variable);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Trigger-Variablen: " + exception.Message);
            }
        }

        [HandleProcessCorruptedStateExceptions]
        [SecurityCritical]
        private static void CopyAnimationCycle(HMITrigger source, HMITrigger target, string owner, List<string> warnings)
        {
            try
            {
                target.AnimationCycleType = source.AnimationCycleType;
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Animationszyklus: " + exception.Message);
            }
        }

        private static void CopySourceLink(HMISourceLink source, HMISourceLink target, string owner, List<string> warnings)
        {
            try
            {
                target.Type = source.Type;
                target.ObjectName = source.ObjectName ?? string.Empty;
                target.AutomationName = source.AutomationName;
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Direktverbindung Quelle: " + exception.Message);
            }
        }

        private static void CopyDestLink(HMIDestLink source, HMIDestLink target, string owner, List<string> warnings)
        {
            try
            {
                target.Type = source.Type;
                target.ObjectName = source.ObjectName ?? string.Empty;
                target.AutomationName = source.AutomationName;
            }
            catch (Exception exception)
            {
                warnings.Add(owner + " Direktverbindung Ziel: " + exception.Message);
            }
        }

        private static void CopyTooltipTexts(HMIObject source, HMIObject target, IList<int> languageIds, List<string> warnings)
        {
            HMILanguageTexts sourceTexts = null;
            HMILanguageTexts targetTexts = null;
            try
            {
                sourceTexts = source.LDTooltipTexts;
                targetTexts = target.LDTooltipTexts;
                if (sourceTexts == null || targetTexts == null)
                    return;

                int count = sourceTexts.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMILanguageText text = null;
                    HMILanguageText existing = null;
                    try
                    {
                        text = sourceTexts[i];
                        if (!UsesLanguage(languageIds, text.LanguageID))
                            continue;

                        try
                        {
                            existing = targetTexts.get_ItemByLCID(text.LanguageID);
                        }
                        catch (Exception)
                        {
                            existing = null;
                        }

                        if (existing == null)
                            targetTexts.Add(text.LanguageID, text.DisplayName ?? string.Empty);
                        else
                            existing.DisplayName = text.DisplayName ?? string.Empty;
                    }
                    finally
                    {
                        ComValues.Release(existing);
                        ComValues.Release(text);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add("Tooltip-Texte: " + exception.Message);
            }
            finally
            {
                ComValues.Release(sourceTexts);
                ComValues.Release(targetTexts);
            }
        }

        private static void CopyUserData(HMIObject source, HMIObject target, List<string> warnings)
        {
            HMIProperty sourceData = null;
            HMIProperty targetData = null;
            try
            {
                sourceData = source.UserData;
                targetData = target.UserData;
                targetData.value = sourceData.value;
            }
            catch (Exception exception)
            {
                warnings.Add("UserData: " + exception.Message);
            }
            finally
            {
                ComValues.Release(sourceData);
                ComValues.Release(targetData);
            }
        }

        private static Dictionary<string, HMIProperty> MapProperties(HMIObject obj, List<string> warnings)
        {
            Dictionary<string, HMIProperty> map = new Dictionary<string, HMIProperty>(StringComparer.OrdinalIgnoreCase);
            HMIProperties properties = null;
            try
            {
                properties = obj.Properties;
                int count = properties.Count;
                for (int i = 1; i <= count; i++)
                {
                    HMIProperty property = null;
                    bool keep = false;
                    try
                    {
                        property = properties[i];
                        if (!string.IsNullOrEmpty(property.Name) && !map.ContainsKey(property.Name))
                        {
                            map.Add(property.Name, property);
                            keep = true;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    finally
                    {
                        if (!keep)
                            ComValues.Release(property);
                    }
                }
            }
            catch (Exception exception)
            {
                warnings.Add("Eigenschaften lesen: " + exception.Message);
            }
            finally
            {
                ComValues.Release(properties);
            }

            return map;
        }

        private static void ReleaseProperties(Dictionary<string, HMIProperty> map)
        {
            if (map == null)
                return;

            foreach (HMIProperty property in map.Values)
                ComValues.Release(property);
            map.Clear();
        }

        private static string SafePropertyName(HMIProperty property)
        {
            try
            {
                return property.Name ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static object ReadGeometry(HMIObject obj, string name, List<string> warnings)
        {
            HMIProperty property = null;
            try
            {
                property = GeometryProperty(obj, name);
                return ReadValue(property, name, warnings);
            }
            catch (Exception exception)
            {
                warnings.Add(name + ": " + exception.Message);
                return null;
            }
            finally
            {
                ComValues.Release(property);
            }
        }

        private static void WriteGeometry(HMIObject obj, string name, object value, List<string> warnings)
        {
            HMIProperty property = null;
            try
            {
                property = GeometryProperty(obj, name);
                SetPropertyValue(property, value, name, warnings);
            }
            catch (Exception exception)
            {
                warnings.Add(name + ": " + exception.Message);
            }
            finally
            {
                ComValues.Release(property);
            }
        }

        private static HMIProperty GeometryProperty(HMIObject obj, string name)
        {
            if (string.Equals(name, "Left", StringComparison.Ordinal))
                return obj.Left;
            if (string.Equals(name, "Top", StringComparison.Ordinal))
                return obj.Top;
            if (string.Equals(name, "Width", StringComparison.Ordinal))
                return obj.Width;
            if (string.Equals(name, "Height", StringComparison.Ordinal))
                return obj.Height;
            return obj.Layer;
        }

        private static List<int> LanguageIds(IList<int> requested, int fallback, List<string> warnings)
        {
            List<int> ids = new List<int>();
            if (requested != null)
            {
                for (int i = 0; i < requested.Count; i++)
                {
                    int id = requested[i];
                    if (id != 0 && !ids.Contains(id))
                        ids.Add(id);
                }
            }

            if (ids.Count == 0)
            {
                ids.Add(fallback);
                warnings.Add("Keine Sprache ausgewählt, es wird die aktuelle Datensprache verwendet.");
            }

            return ids;
        }

        private static bool UsesLanguage(IList<int> languageIds, int languageId)
        {
            if (languageIds == null || languageIds.Count == 0)
                return true;
            for (int i = 0; i < languageIds.Count; i++)
            {
                if (languageIds[i] == languageId)
                    return true;
            }

            return false;
        }

        private static object ReadValue(HMIProperty property, string label, List<string> warnings)
        {
            try
            {
                return property.value;
            }
            catch (Exception exception)
            {
                warnings.Add(label + ": " + exception.Message);
                return null;
            }
        }

        private static void SetPropertyValue(HMIProperty property, object value, string label, List<string> warnings)
        {
            if (value == null)
                return;

            try
            {
                property.value = value;
            }
            catch (Exception exception)
            {
                warnings.Add(label + ": " + exception.Message);
            }
        }
    }
}
