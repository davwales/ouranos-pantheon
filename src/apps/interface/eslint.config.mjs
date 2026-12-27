import coreWebVitalsConfig from "eslint-config-next/core-web-vitals";

const MODULES = ["hermes", "hestia", "plutus"];
const moduleFolder = (name) => `./src/app/(${name})`;

/** What the app shell may import from a module. The rest of the module's folder is private. */
const MODULE_PUBLIC_PATHS = ["./navigation.ts", "./_api", "./_dashboard"];

/** The app shell: the only code that knows every module, like the gateway on the backend. */
const APP_SHELL = ["./src/app/_components", "./src/app/layout.tsx", "./src/app/page.tsx"];

const moduleBoundaries = [
  {
    target: ["./src/components", "./src/hooks", "./src/lib", "./src/stores"],
    from: "./src/app",
    message: "Shared code can't depend on a module. Move it into the module that uses it.",
  },
  ...MODULES.map((name) => ({
    target: moduleFolder(name),
    from: [
      "./src/app/_components",
      ...MODULES.filter((other) => other !== name).map(moduleFolder),
    ],
    message: "A module can't depend on another module or on the app shell.",
  })),
  ...MODULES.map((name) => ({
    target: APP_SHELL,
    from: moduleFolder(name),
    except: MODULE_PUBLIC_PATHS,
    message: `Only ${MODULE_PUBLIC_PATHS.join(", ")} are public.`,
  })),
];

const eslintConfig = [
  ...coreWebVitalsConfig,
  {
    // TanStack Table v8 is incompatible with the React Compiler. The affected
    // components already carry a "use no memo" directive so the compiler skips
    // them. The rule still fires at the call-site regardless of that directive,
    // so we disable it here until TanStack Table adds React Compiler support.
    rules: {
      "react-hooks/incompatible-library": "off",
    },
  },
  {
    rules: {
      "import/no-restricted-paths": [
        "error",
        { basePath: import.meta.dirname, zones: moduleBoundaries },
      ],
    },
  },
];

export default eslintConfig;
