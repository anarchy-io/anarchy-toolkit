The wiring: the dependency-injection modules (`IDependencyInjectionModule`, `ModuleAppSettingsBase`) that register the
Infrastructure implementations of the Core contracts, and the validated settings, so an application composes itself by
applying modules instead of registering services one by one.
