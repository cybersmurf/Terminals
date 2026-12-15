using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Terminals.Configuration;

namespace Terminals.Connections
{
    internal class PluginsLoader : IPluginsLoader
    {
        private readonly string[] enabledPlugins;

        public PluginsLoader(IPluginSettings settings)
        {
            this.enabledPlugins = settings.DisabledPlugins;
        }

        public IEnumerable<IConnectionPlugin> Load()
        {
            List<string> allPluginAssemblies = FindPluginAssemblies()
                .Where(p => !enabledPlugins.Contains(p))
                .ToList();

            var availablePlugins = allPluginAssemblies.SelectMany(LoadAssemblyPlugins)
                    .ToList();

            if (!availablePlugins.Any())
                throw new ApplicationException("No available protocol plugin was loaded.");

            return availablePlugins;
        }

        private static IEnumerable<IConnectionPlugin> LoadAssemblyPlugins(string pluginFile)
        {
            try
            {
                Assembly pluginAssembly = Assembly.LoadFrom(pluginFile);
                var types = FindAllPluginTypes(pluginAssembly);
                return types.Select(Activator.CreateInstance).OfType<IConnectionPlugin>();
            }
            catch (Exception exception)
            {
                string message = string.Format("Unable to load plugins from '{0}'.", pluginFile);
                Logging.Info(message, exception);
                return new IConnectionPlugin[0];
            }
        }

        public IEnumerable<PluginDefinition> FindAvailablePlugins()
        {
            IEnumerable<string> allPluginAssemblies = FindPluginAssemblies();
            return allPluginAssemblies.Select(LoadPlugDefinition)
                .ToList();
        }

        private static PluginDefinition LoadPlugDefinition(string pluginFile)
        {
            string description = GetAssemblyDescription(pluginFile);
            return new PluginDefinition(pluginFile, description);
        }

        /// <summary>
        /// Compiler writes the AssemblyDescriptionAttribute to the file version Comments,
        /// so the assembly doesn't have to be loaded (reflection only load isn't available in .NET 5+).
        /// </summary>
        private static string GetAssemblyDescription(string pluginFile)
        {
            FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(pluginFile);
            return versionInfo.Comments ?? string.Empty;
        }

        private static IEnumerable<string> FindPluginAssemblies()
        {
            string[] pluginDirectories = FindPluginDirectories();
            return FindAllPluginAssemblies(pluginDirectories);
        }

        private static IEnumerable<Type> FindAllPluginTypes(Assembly pluginAssembly)
        {
            return pluginAssembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface && t.GetInterface(typeof(IConnectionPlugin).FullName) != null);
        }

        private static string[] FindPluginDirectories()
        {
            try
            {
                string pluginsDirectory = FindBasePluginDirectory();
                return Directory.GetDirectories(pluginsDirectory);
            }
            catch (Exception exception)
            {
                Logging.Info("Unable to open plugins directory.", exception);
                return new string[0];
            }
        }

        internal static string FindBasePluginDirectory()
        {
            string applicationDirectory = Path.GetDirectoryName(typeof(PluginsLoader).Assembly.Location);
            string pluginsDirectory = Path.Combine(applicationDirectory, "Plugins");
            return pluginsDirectory;
        }

        private static IEnumerable<string> FindAllPluginAssemblies(string[] pluginDirectories)
        {
            return pluginDirectories.SelectMany(FindPluginAssemblies);
        }

        private static string[] FindPluginAssemblies(string pluginDirectory)
        {
            try
            {
                return Directory.GetFiles(pluginDirectory, "Terminals.Plugins.*.dll");
            }
            catch (Exception exception)
            {
                string message = string.Format("Unable to load plugins list from '{0}'.", pluginDirectory);
                Logging.Info(message, exception);
                return new string[0];
            }
        }
    }
}