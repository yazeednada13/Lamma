import { lazy, type ComponentType, type LazyExoticComponent } from "react";

// React.lazy itself is typed over ComponentType<any>; the page keeps its own props type through M[K].
// eslint-disable-next-line @typescript-eslint/no-explicit-any
type AnyComponent = ComponentType<any>;

/**
 * Route-level code splitting (12.B1): `lazyNamed(loader, "OrdersPage")`, where the loader dynamically imports the page module, loads a named
 * export on first render, so each page becomes its own chunk. Render it inside a <Suspense> (the layouts have one).
 */
export function lazyNamed<M extends Record<K, AnyComponent>, K extends string>(load: () => Promise<M>, name: K): LazyExoticComponent<M[K]> {
  return lazy(async () => ({ default: (await load())[name] }));
}
