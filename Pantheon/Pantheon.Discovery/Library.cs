using System.Reflection;
using System.Runtime.CompilerServices;
using Pantheon;
using Pantheon.Common;

namespace Pantheon.Discovery
{

    /// <summary>
    /// Discovers and creates Pantheon modules from assemblies.
    /// </summary>
    public static class ModuleDiscovery
    {
        /// <summary>
        /// A function that governs what types are considered module types.
        /// </summary>
        /// <typeparam name="TApplication"></typeparam>
        /// <typeparam name="TBuilder"></typeparam>
        /// <param name="type"></param>
        /// <returns></returns>
        private static bool IsModuleType<TApplication, TBuilder>(Type type)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            return type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters && typeof(IModule<TApplication, TBuilder>).IsAssignableFrom(type);
        }

        /// <summary>
        /// Finds concrete module types in the specified assemblies and creates their instances.
        /// </summary>
        /// <param name="assemblies">The assemblies to scan.</param>
        /// <param name="moduleFactory">
        /// An optional factory for creating discovered module types. When omitted, each module
        /// must have a public parameterless constructor.
        /// </param>
        /// <param name="configurationAssembly">
        /// The assembly to search for module configuration classes. Defaults to the calling assembly.
        /// </param>
        /// <returns>The discovered module instances in assembly and type enumeration order.</returns>
        /// <exception cref="PantheonPackageException">An assembly or the assembly collection is null.</exception>
        /// <exception cref="PantheonPackageException">An assembly cannot be scanned or a module cannot be created.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IReadOnlyList<IModule<TApplication, TBuilder>> DiscoverModules<TApplication, TBuilder>(
            IEnumerable<Assembly> assemblies,
            Func<Type, IModule<TApplication, TBuilder>>? moduleFactory = null,
            Assembly? configurationAssembly = null)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            if (assemblies is null)
            {
                throw new PantheonPackageException(
                    "The assembly collection cannot be null. Supply one or more assemblies to scan.",
                    "PANTHEONMOD000110");
            }

            configurationAssembly ??= Assembly.GetCallingAssembly();

            var discoveredTypes = new HashSet<Type>();
            var modules = new List<IModule<TApplication, TBuilder>>();

            foreach (var assembly in assemblies)
            {
                if (assembly is null)
                {
                    throw new PantheonPackageException(
                        "The assembly collection contains a null entry. Remove it or provide an assembly to scan.",
                        "PANTHEONMOD000111");
                }

                foreach (var moduleType in GetLoadableTypes(assembly))
                {
                    if (!IsModuleType<TApplication, TBuilder>(moduleType) || !discoveredTypes.Add(moduleType))
                    {
                        continue;
                    }

                    var module = CreateModule<TApplication, TBuilder>(moduleType, moduleFactory);
                    modules.Add(ConfigureDiscoveredModule<TApplication, TBuilder>(
                        moduleType,
                        module,
                        configurationAssembly));
                }
            }

            return modules;
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                var loadErrors = exception.LoaderExceptions
                    .Where(error => error is not null)
                    .Select(error => error!.Message);
                throw new PantheonPackageException(
                    $"Could not load all types from assembly '{assembly.FullName}'. Loader errors: {string.Join(" | ", loadErrors)}",
                    "PANTHEONMOD000101");
            }
        }

        private static IModule<TApplication, TBuilder> CreateModule<TApplication, TBuilder>(
            Type moduleType,
            Func<Type, IModule<TApplication, TBuilder>>? moduleFactory)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            object? module;
            try
            {
                module = moduleFactory is null
                    ? Activator.CreateInstance(moduleType)
                    : moduleFactory(moduleType);
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Could not create module '{moduleType.FullName}'. Provide a factory when the module requires constructor dependencies, and inspect the inner exception for details from its constructor or factory.",
                    "PANTHEONMOD000102",
                    exception);
            }

            return module as IModule<TApplication, TBuilder>
                ?? throw new PantheonPackageException(
                    $"The module factory did not return an instance of '{moduleType.FullName}'. Return an object implementing the requested module interface.",
                    "PANTHEONMOD000103");
        }

        private static IModule<TApplication, TBuilder> ConfigureDiscoveredModule<TApplication, TBuilder>(
            Type moduleType,
            IModule<TApplication, TBuilder> module,
            Assembly configurationAssembly)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            var configurationType = FindConventionConfigurationType(moduleType, configurationAssembly);
            var configurableModuleInterfaces = moduleType.GetInterfaces()
                .Where(interfaceType =>
                    interfaceType.IsGenericType &&
                    interfaceType.GetGenericTypeDefinition() == typeof(IConfigurableModule<,,>) &&
                    interfaceType.GetGenericArguments()[0] == typeof(TApplication) &&
                    interfaceType.GetGenericArguments()[1] == typeof(TBuilder))
                .ToArray();

            if (configurableModuleInterfaces.Length == 0)
            {
                if (configurationType is not null)
                {
                    throw new PantheonPackageException(
                        $"A configuration type named '{configurationType.FullName}' was found for module '{moduleType.FullName}', but the module does not implement IConfigurableModule.",
                        "PANTHEONMOD000115");
                }

                return module;
            }

            if (configurableModuleInterfaces.Length > 1)
            {
                throw new PantheonPackageException(
                    $"Module '{moduleType.FullName}' implements more than one configurable module contract for the requested application and builder types.",
                    "PANTHEONMOD000116");
            }

            if (configurationType is null)
            {
                return module;
            }

            var fluentConfigurationType = configurableModuleInterfaces[0].GetGenericArguments()[2];
            var configurationContract = typeof(IModuleConfiguration<>).MakeGenericType(fluentConfigurationType);
            if (!configurationType.IsClass ||
                configurationType.IsAbstract ||
                configurationType.ContainsGenericParameters ||
                !configurationContract.IsAssignableFrom(configurationType))
            {
                throw new PantheonPackageException(
                    $"Configuration type '{configurationType.FullName}' must be a concrete class implementing '{configurationContract.FullName}'.",
                    "PANTHEONMOD000117");
            }

            object? fluentConfiguration;
            try
            {
                fluentConfiguration = configurableModuleInterfaces[0]
                    .GetProperty("FluentConfiguration")!
                    .GetValue(module);
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Could not read the fluent configuration from module '{moduleType.FullName}'.",
                    "PANTHEONMOD000118",
                    GetInvocationException(exception));
            }

            if (fluentConfiguration is null)
            {
                throw new PantheonPackageException(
                    $"Module '{moduleType.FullName}' returned a null fluent configuration.",
                    "PANTHEONMOD000118");
            }

            object configuration;
            try
            {
                configuration = Activator.CreateInstance(configurationType)
                    ?? throw new InvalidOperationException(
                        $"Could not create an instance of '{configurationType.FullName}'.");
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Could not create module configuration '{configurationType.FullName}'. Provide a public parameterless constructor.",
                    "PANTHEONMOD000119",
                    GetInvocationException(exception));
            }

            try
            {
                configurationContract
                    .GetMethod(nameof(IModuleConfiguration<object>.Configure))!
                    .Invoke(configuration, [fluentConfiguration]);
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Configuration '{configurationType.FullName}' threw while configuring module '{moduleType.FullName}'.",
                    "PANTHEONMOD000120",
                    GetInvocationException(exception));
            }

            return module;
        }

        private static Type? FindConventionConfigurationType(Type moduleType, Assembly configurationAssembly)
        {
            var moduleName = moduleType.Name;
            var genericMarker = moduleName.IndexOf('`');
            if (genericMarker >= 0)
            {
                moduleName = moduleName[..genericMarker];
            }

            var configurationTypeName = string.IsNullOrEmpty(moduleType.Namespace)
                ? $"{moduleName}Configuration"
                : $"{moduleType.Namespace}.{moduleName}Configuration";

            return configurationAssembly.GetType(configurationTypeName);
        }

        private static Exception GetInvocationException(Exception exception)
        {
            if (exception is TargetInvocationException invocationException &&
                invocationException.InnerException is Exception innerException)
            {
                return innerException;
            }

            return exception;
        }
    }

    /// <summary>
    /// Orders modules so that each module's dependencies precede it.
    /// </summary>
    public static class ModuleDependencySorter
    {
        /// <summary>
        /// Sorts module instances into dependency order.
        /// </summary>
        /// <param name="modules">The modules to sort.</param>
        /// <returns>Modules in dependency order, preserving input order where possible.</returns>
        /// <exception cref="PantheonPackageException">The module collection or an entry is null.</exception>
        /// <exception cref="PantheonPackageException">
        /// A module type is duplicated, a dependency is missing, or dependencies contain a cycle.
        /// </exception>
        public static IReadOnlyList<IModule<TApplication, TBuilder>> SortModules<TApplication, TBuilder>(
            IEnumerable<IModule<TApplication, TBuilder>> modules)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            if (modules is null)
            {
                throw new PantheonPackageException(
                    "The module collection cannot be null. Supply the modules to order.",
                    "PANTHEONMOD000112");
            }

            var moduleList = modules.ToList();
            var modulesByType = new Dictionary<Type, IModule<TApplication, TBuilder>>();
            var moduleOrder = new Dictionary<Type, int>();

            for (var index = 0; index < moduleList.Count; index++)
            {
                var module = moduleList[index]
                    ?? throw new PantheonPackageException(
                        "The module collection contains a null entry. Remove it or provide a module instance.",
                        "PANTHEONMOD000113");
                var moduleType = module.GetType();

                if (!modulesByType.TryAdd(moduleType, module))
                {
                    throw new PantheonPackageException(
                        $"Module type '{moduleType.FullName}' was provided more than once. Register each module type only once.",
                        "PANTHEONMOD000104");
                }

                moduleOrder.Add(moduleType, index);
            }

            var dependentModules = modulesByType.Keys.ToDictionary(
                moduleType => moduleType,
                _ => new List<Type>());
            var dependencyCounts = modulesByType.Keys.ToDictionary(moduleType => moduleType, _ => 0);

            foreach (var module in moduleList)
            {
                var moduleType = module.GetType();
                Type[]? dependencies;
                try
                {
                    dependencies = module.Dependencies;
                }
                catch (Exception exception)
                {
                    throw new PantheonPackageException(
                        $"Module '{moduleType.FullName}' threw while reporting its dependencies.",
                        "PANTHEONMOD000105",
                        exception);
                }

                if (dependencies is null)
                {
                    throw new PantheonPackageException(
                        $"Module '{moduleType.FullName}' returned a null dependency list. Return an empty array when the module has no dependencies.",
                        "PANTHEONMOD000106");
                }

                foreach (var dependencyType in dependencies.Distinct())
                {
                    if (dependencyType is null)
                    {
                        throw new PantheonPackageException(
                            $"Module '{moduleType.FullName}' contains a null dependency. Remove the null entry or specify a module type.",
                            "PANTHEONMOD000107");
                    }

                    if (!modulesByType.ContainsKey(dependencyType))
                    {
                        throw new PantheonPackageException(
                            $"Module '{moduleType.FullName}' depends on '{dependencyType.FullName}', which was not discovered. Include that module in the collection before sorting.",
                            "PANTHEONMOD000108");
                    }

                    dependentModules[dependencyType].Add(moduleType);
                    dependencyCounts[moduleType]++;
                }
            }

            var readyModules = new PriorityQueue<Type, int>();
            foreach (var (moduleType, index) in moduleOrder)
            {
                if (dependencyCounts[moduleType] == 0)
                {
                    readyModules.Enqueue(moduleType, index);
                }
            }

            var sortedModules = new List<IModule<TApplication, TBuilder>>(moduleList.Count);

            while (readyModules.TryDequeue(out var readyModuleType, out _))
            {
                sortedModules.Add(modulesByType[readyModuleType]);

                foreach (var dependentModuleType in dependentModules[readyModuleType])
                {
                    dependencyCounts[dependentModuleType]--;
                    if (dependencyCounts[dependentModuleType] == 0)
                    {
                        readyModules.Enqueue(dependentModuleType, moduleOrder[dependentModuleType]);
                    }
                }
            }

            if (sortedModules.Count != moduleList.Count)
            {
                var cycleModules = moduleOrder.Keys
                    .Where(moduleType => dependencyCounts[moduleType] > 0)
                    .Select(moduleType => moduleType.FullName);
                throw new PantheonPackageException(
                    $"Module dependencies contain a cycle involving: {string.Join(", ", cycleModules)}. Remove a dependency edge to make the modules acyclic.",
                    "PANTHEONMOD000109");
            }

            return sortedModules;
        }
    }

    /// <summary>
    /// Registers discovered modules with a modular application.
    /// </summary>
    public static class ModuleRegistration
    {
        /// <summary>
        /// Discovers modules in the specified assemblies, orders them by dependency, and registers them.
        /// </summary>
        /// <remarks>
        /// Convention-based configuration classes are searched for in the calling assembly.
        /// </remarks>
        /// <param name="application">The application to configure.</param>
        /// <param name="assemblies">The assemblies to scan.</param>
        /// <param name="moduleFactory">
        /// An optional factory for creating discovered module types. When omitted, each module
        /// must have a public parameterless constructor.
        /// </param>
        /// <returns>The configured application.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static ModularApplication<TApplication, TBuilder> AddModulesFromAssemblies<TApplication, TBuilder>(
            this ModularApplication<TApplication, TBuilder> application,
            IEnumerable<Assembly> assemblies,
            Func<Type, IModule<TApplication, TBuilder>>? moduleFactory = null)
            where TApplication : class, IApplication
            where TBuilder : IApplicationBuilder<TApplication>
        {
            if (application is null)
            {
                throw new PantheonPackageException(
                    "The modular application cannot be null. Supply an application to configure.",
                    "PANTHEONMOD000114");
            }
            var configurationAssembly = Assembly.GetCallingAssembly();
            var discoveredModules = ModuleDiscovery.DiscoverModules<TApplication, TBuilder>(
                assemblies,
                moduleFactory,
                configurationAssembly);
            var sortedModules = ModuleDependencySorter.SortModules(discoveredModules);

            foreach (var module in sortedModules)
            {
                application.AddModule(module);
            }

            return application;
        }
    }
}
