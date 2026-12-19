using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mono.Cecil;
using Pulsar.Protocol.Interface;
using Pulsar.Shared.Arguments;

namespace Pulsar.Shared;

public class Preloader
{
    private const string ClassName = "Preloader";
    private const string TargetName = "TargetDLLs";
    private const string PatchName = "Patch";
    private const string PreHookName = "Initialize";
    private const string PostHookName = "Finish";

    public bool HasPatches => preloaders.Count > 0;

    private readonly List<Type> preloaders = [];
    private readonly Dictionary<string, List<MethodInfo>> patches = [];

    public Preloader(IEnumerable<Assembly> assemblies)
    {
        foreach (Assembly assembly in assemblies)
        {
            Type preloader = assembly.GetType(ClassName);
            if (preloader is not null)
                AddPreloader(preloader);
        }
    }

    private void AddPreloader(Type type)
    {
        if (!preloaders.Contains(type))
            preloaders.Add(type);
    }

    public void PreHooks() => InvokeHooks(PreHookName);

    public void Patch(string gameDir, string cacheDir)
    {
        foreach (Type type in preloaders)
        {
            try
            {
                AddPatches(type);
            }
            catch (Exception e)
            {
                string name = type.Assembly.GetName().Name;
                Fail($"Failed to read preloader plugin '{name}'", e);
            }
        }

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(gameDir);

        var readerParams = new ReaderParameters() { AssemblyResolver = resolver };

        if (!Directory.Exists(cacheDir))
            Directory.CreateDirectory(cacheDir);

        foreach (var kvp in patches)
        {
            string dll = kvp.Key;
            string seDll = Path.Combine(gameDir, dll);
            string newDll = Path.Combine(cacheDir, dll);
            List<MethodInfo> patchMethods = kvp.Value;

            if (IsLoaded(Path.GetFileNameWithoutExtension(dll)))
                Fail($"Target '{dll}' for {GetPluginNames(patchMethods)} is already loaded");

            if (!File.Exists(seDll))
                Fail($"Target '{dll}' for {GetPluginNames(patchMethods)} could not be found");

            // Can skip non-deterministic Preloaders: use with caution!
            if (Flags.Current.LazyPreload && File.Exists(newDll))
            {
                AsmResolver.LoadPatched(newDll, patchMethods);
                continue;
            }

            var asmDef = AssemblyDefinition.ReadAssembly(seDll, readerParams);
            foreach (MethodInfo patchMethod in patchMethods)
            {
                object[] args = [asmDef];
                Invoke(patchMethod, args);
                asmDef = (AssemblyDefinition)args[0];
            }

            // Mono.Cecil does not support writing mixed mode assemblies (used by SE2)
            // Forcing ILOnly is safe because R2R preserves the original IL as a fallback.
            asmDef.MainModule.Attributes |= ModuleAttributes.ILOnly;

            // CLR does not respect pure in-memory references when resolving
            asmDef.Write(newDll);
            AsmResolver.LoadPatched(newDll, patchMethods);
        }

        foreach (string file in Directory.GetFiles(cacheDir))
            if (!patches.ContainsKey(Path.GetFileName(file)))
                File.Delete(file);
    }

    public void PostHooks() => InvokeHooks(PostHookName);

    private void InvokeHooks(string name)
    {
        foreach (Type type in preloaders)
            if (GetMethod(type, name, []) is MethodInfo hook)
                Invoke(hook);
    }

    private static bool IsLoaded(string simpleName)
    {
        bool IsEqual(Assembly asm)
        {
            string name = asm.GetName().Name;
            return string.Equals(name, simpleName, StringComparison.OrdinalIgnoreCase);
        }

        return AppDomain.CurrentDomain.GetAssemblies().Any(IsEqual);
    }

    private void AddPatches(Type type)
    {
        IEnumerable<string> targets = GetSequence<string>(type, TargetName);
        if (targets is null)
            return;

        MethodInfo patchMethod =
            GetMethod(type, PatchName, [typeof(AssemblyDefinition)])
            ?? GetMethod(type, PatchName, [typeof(AssemblyDefinition).MakeByRefType()]);

        if (patchMethod is null)
            throw new InvalidOperationException("No Patch method defined.");

        foreach (string dll in targets)
        {
            if (patches.TryGetValue(dll, out List<MethodInfo> methods))
                methods.Add(patchMethod);
            else
                patches.Add(dll, [patchMethod]);
        }
    }

    private static MethodInfo GetMethod(Type type, string name, Type[] signature)
    {
        MethodInfo mi = AccessTools.Method(type, name, signature);
        bool valid = mi is not null && mi.IsStatic && mi.IsPublic && mi.ReturnType == typeof(void);
        return valid ? mi : null;
    }

    private static IEnumerable<T> GetSequence<T>(Type type, string name)
    {
        var targetsProp = type.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        if (targetsProp?.GetValue(null) is IEnumerable<T> targets)
            return targets;
        return null;
    }

    private static string GetAssemblyName(MethodInfo method) =>
        $"'{method.DeclaringType.Assembly.GetName().Name}'";

    private static string GetPluginNames(IEnumerable<MethodInfo> methods) =>
        "preloader plugin(s) " + string.Join(", ", methods.Select(GetAssemblyName));

    private static void Invoke(MethodInfo method, params object[] args)
    {
        try
        {
            method.Invoke(null, args);
        }
        catch (Exception e)
        {
            string name = GetAssemblyName(method);
            Fail($"Preloader plugin {name} failed in {method.Name}", e);
        }
    }

    private static void Fail(string message, Exception e = null)
    {
        LogFile.Error(e is null ? message : $"{message}\n{e}");

        if (e is not null)
            message += "\n" + e.GetBaseException().Message;

        Tools.ShowMessageBox(message, PromptButtons.Ok, PromptIcon.Error);
        Environment.Exit(1);
    }
}
