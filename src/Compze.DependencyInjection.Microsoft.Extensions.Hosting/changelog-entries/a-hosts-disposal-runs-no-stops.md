- **A host's disposal no longer stops singletons first,** as disposing the container no longer does: see
  Compze.DependencyInjection's changelog. Stop what runs in the background, such as Compze.Tessaging's engine, in a
  hosted service of your own as the host stops.
