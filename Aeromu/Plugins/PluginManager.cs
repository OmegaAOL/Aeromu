using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Yggdrasil;

namespace Aeromu.Plugins
{
    /// <summary>
    /// Discovers and instantiates Yggdrasil protocol plugins from the Plugins directory.
    /// Plugins use the same layout as the shipped packages: Plugins/&lt;name&gt;.smp/smp.*.dll.
    /// </summary>
    internal static class PluginManager
    {
        public const string PluginDirectoryName = "Plugins";
        public const string PreferredPluginInternalName = "discord";

        private static readonly HashSet<string> _probeDirectories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _resolverRegistered;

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
            RegisterResolver();

            string fullPath = Path.GetFullPath(path);
            _probeDirectories.Add(fullPath);

            var plugins = new List<ICore>();

            foreach (string directory in Directory
                .EnumerateDirectories(fullPath, "*.smp", SearchOption.TopDirectoryOnly)
                .OrderBy(directory => directory, StringComparer.OrdinalIgnoreCase))
            {
                _probeDirectories.Add(Path.GetFullPath(directory));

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
                    Assembly assembly = Assembly.LoadFrom(dll);

                    foreach (Type type in assembly.GetTypes().Where(IsPluginType))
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
                catch (ReflectionTypeLoadException ex)
                {
                    foreach (Exception? loaderException in ex.LoaderExceptions)
                        Debug.WriteLine($"[PluginManager] Loader exception: {loaderException}");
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

            Plugins = Array.Empty<ICore>();
            Plugin = null;
        }

        private static bool IsPluginType(Type type) =>
            !type.IsInterface
            && !type.IsAbstract
            && typeof(ICore).IsAssignableFrom(type)
            && type.GetConstructor(Type.EmptyTypes) is not null;

        private static void RegisterResolver()
        {
            if (_resolverRegistered)
                return;

            AssemblyLoadContext.Default.Resolving += ResolvePluginDependency;
            _resolverRegistered = true;
        }

        private static Assembly? ResolvePluginDependency(
            AssemblyLoadContext context,
            AssemblyName assemblyName)
        {
            string? simpleName = assemblyName.Name;
            if (string.IsNullOrEmpty(simpleName))
                return null;

            // Plugins must share the host's Yggdrasil assembly so ICore and model types
            // have the same identity on both sides of the boundary.
            if (string.Equals(simpleName, "Yggdrasil", StringComparison.OrdinalIgnoreCase))
                return typeof(ICore).Assembly;

            foreach (string directory in _probeDirectories.ToArray())
            {
                string candidate = Path.Combine(directory, simpleName + ".dll");
                if (!File.Exists(candidate))
                    continue;

                try
                {
                    return context.LoadFromAssemblyPath(Path.GetFullPath(candidate));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[PluginManager] Failed to load dependency {candidate}: {ex}");
                }
            }

            return null;
        }
    }
}
