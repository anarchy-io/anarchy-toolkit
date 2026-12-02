# {{ProjectName}}

{{Purpose}}
## Where it fits

This is the only project of the `{{Layer}}` layer, the final one of this single-application solution
(`{{Layers}}`). It is the composition root: it references `{{Lower}}` and nothing references it. Code the application
needs from a lower layer belongs in that layer's library (settings in `Infrastructure`, modules in `Bootstrap`, ...);
keep here what only makes sense for this host: the entry point, the startup under `Composition/`{{Extra}}.

## Run it

```bash
make run_app PROJECT={{ProjectPath}}
```

## Learn more

- [Layering](https://anarchy-io.github.io/anarchy-toolkit/conventions/layering.html) and [code organization](https://anarchy-io.github.io/anarchy-toolkit/conventions/code-organization.html#single-application).
- [Dependency injection](https://anarchy-io.github.io/anarchy-toolkit/conventions/dependency-injection.html): composing the application from modules.
{{Links}}
