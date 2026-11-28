using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Yggdrasil;

namespace Aeromu.Plugins
{
    internal static class PluginManager
    {
        public const string PluginDirectoryName = "Plugins";
        public const string PreferredPluginInternalName = "discord";

        private static readonly List<PluginLoadContext> _loadContexts = new();

        public static ICore[] Plugins { get; private set; } = Array.Empty<ICore>();
        public static ICore? Plugin { get; private set; }
        public static ICall? CallPlugin => Plugin as ICall;
        public static ICaptcha? CaptchaPlugin => Plugin as ICaptcha;

        public static string DefaultPluginPath =>
            Path.Combine(AppContext.BaseDirectory, PluginDirectoryName);

        public static ICore[] Load(
            string? path = null,
            string preferredInternalName = PreferredPluginInternalName,
            Action<ICore>? configure = null)
        {
            path ??= DefaultPluginPath;
            Directory.CreateDirectory(path);

            string fullPath = Path.GetFullPath(path);
            var plugins = new List<ICore>();

            foreach (string directory in Directory
                .EnumerateDirectories(fullPath, "*.smp", SearchOption.TopDirectoryOnly)
                .OrderBy(directory => directory, StringComparer.OrdinalIgnoreCase))
            {
                string? dll = Directory
                    .GetFiles(directory, "smp.*.dll", SearchOption.TopDirectoryOnly)
                    .FirstOrDefault();

                if (string.IsNullOrEmpty(dll))
                {
                    Debug.WriteLine($"[PluginManager] No plugin dll found in folder: {directory}");
                    continue;
                }

                try
                {
                    var context = new PluginLoadContext(Path.GetFullPath(directory));
                    _loadContexts.Add(context);

                    Assembly assembly = context.LoadFromAssemblyPath(Path.GetFullPath(dll));
                    Type[] types;
                    try
                    {
                        types = assembly.GetTypes();
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        foreach (Exception? loaderException in ex.LoaderExceptions)
                            Debug.WriteLine($"[PluginManager] Loader exception: {loaderException}");
                        types = ex.Types.Where(type => type is not null).Select(type => type!).ToArray();
                    }

                    foreach (Type type in types.Where(IsPluginType))
                    {
                        try
                        {
                            var instance = (ICore)Activator.CreateInstance(type)!;
                            configure?.Invoke(instance);
                            plugins.Add(instance);
                            Debug.WriteLine($"[PluginManager] Loaded {instance.InternalName} from {dll}");
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[PluginManager] Could not create plugin type {type.FullName}: {ex}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PluginManager] Failed to load plugin from {dll}: {ex}");
                }
            }

            Plugins = plugins.ToArray();
            Plugin = Plugins.FirstOrDefault(plugin =>
                         string.Equals(
                             plugin.InternalName,
                             preferredInternalName,
                             StringComparison.OrdinalIgnoreCase))
                     ?? Plugins.FirstOrDefault();

            if (Plugin is null)
                Debug.WriteLine($"[PluginManager] No plugins detected in {fullPath}");

            return Plugins;
        }

        public static void DisposeAll()
        {
            foreach (ICore plugin in Plugins)
            {
                try
                {
                    plugin.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PluginManager] Failed to dispose {plugin.InternalName}: {ex}");
                }
            }

            foreach (PluginLoadContext context in _loadContexts)
                context.Unload();

            _loadContexts.Clear();
            Plugins = Array.Empty<ICore>();
            Plugin = null;
        }

        private static bool IsPluginType(Type type) =>
            !type.IsInterface
            && !type.IsAbstract
            && typeof(ICore).IsAssignableFrom(type)
            && type.GetConstructor(Type.EmptyTypes) is not null;

        private sealed class PluginLoadContext : AssemblyLoadContext
        {
            private readonly string _pluginDirectory;

            public PluginLoadContext(string pluginDirectory)
                : base(isCollectible: true) =>
                _pluginDirectory = pluginDirectory;

            protected override Assembly? Load(AssemblyName assemblyName)
            {
                string? simpleName = assemblyName.Name;
                if (string.IsNullOrEmpty(simpleName))
                    return null;

                if (string.Equals(simpleName, "Yggdrasil", StringComparison.OrdinalIgnoreCase))
                    return typeof(ICore).Assembly;

                string candidate = Path.Combine(_pluginDirectory, simpleName + ".dll");
                if (!File.Exists(candidate))
                    return null;

                try
                {
                    return LoadFromAssemblyPath(Path.GetFullPath(candidate));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PluginManager] Failed to load plugin dependency {candidate}: {ex}");
                    return null;
                }
            }
        }
    }
}
