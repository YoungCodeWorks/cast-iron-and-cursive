import { bucket, defineRailway, postgres, preserve, project, ref, service } from "railway/iac";

export default defineRailway(() => {
  const region = "iad";
  const sharedInputs = [
    "/src/CastIronAndCursive.ServiceDefaults/**",
    "/Directory.Build.props",
    "/global.json",
    "/.dockerignore",
  ];
  // Railway stores a disconnected source as absent. The workflow checks both live sources.
  const frontend = service("frontend", {
    build: {
      buildEnvironment: "V3", builder: "DOCKERFILE", dockerfilePath: "release/frontend/Dockerfile",
      watchPatterns: [
        "/src/client/**",
        "/src/CastIronAndCursive.Frontend/**",
        "/release/frontend/Dockerfile",
        ...sharedInputs,
      ],
    },
    healthcheck: "/health",
    healthcheckTimeout: 60,
    replicas: { [region]: 1 },
    deploy: { sleepApplication: true },
    domains: ["castironandcursive.com"],
    env: { CookbookHost: preserve(), RAILWAY_DOCKERFILE_PATH: preserve() },
  });

  const cookbook = postgres("cookbook", {
    region,
    volume: { region, sizeMB: 5000 },
  });
  cookbook.deploy = { ...cookbook.deploy, sleepApplication: true };
  const photos = bucket("photos", { region });

  const api = service("api", {
    build: {
      buildEnvironment: "V3", builder: "DOCKERFILE", dockerfilePath: "release/api/Dockerfile",
      watchPatterns: [
        "/src/CastIronAndCursive.Web/**",
        "/src/CastIronAndCursive.Family/**",
        "/src/CastIronAndCursive.Recipes/**",
        "/src/CastIronAndCursive.Database/**",
        "/dotnet-tools.json",
        "/release/api/Dockerfile",
        ...sharedInputs,
      ],
    },
    preDeploy: "/app/efbundle",
    healthcheck: "/health",
    healthcheckTimeout: 60,
    replicas: { [region]: 1 },
    deploy: { sleepApplication: true, preDeployTimeoutSeconds: 300 },
    env: {
      RAILWAY_DOCKERFILE_PATH: "/release/api/Dockerfile",
      ConnectionStrings__cookbook: `Host=${cookbook.env.RAILWAY_PRIVATE_DOMAIN};Port=${cookbook.env.PGPORT};Database=${cookbook.env.PGDATABASE};Username=${cookbook.env.PGUSER};Password=${cookbook.env.PGPASSWORD};SSL Mode=Require`,
      Photos__Endpoint: ref(photos, "ENDPOINT"),
      Photos__Bucket: ref(photos, "BUCKET"),
      Photos__AccessKey: ref(photos, "ACCESS_KEY_ID"),
      Photos__SecretKey: ref(photos, "SECRET_ACCESS_KEY"),
      Photos__Region: ref(photos, "REGION"),
      Authentication__Descope__Enabled: "true",
      Authentication__Descope__PublicOrigin: "https://app.castironandcursive.com",
      Authentication__Descope__Issuer: preserve(),
      Authentication__Descope__ClientId: preserve(),
      Authentication__Descope__ClientSecret: preserve(),
      Family__OwnerEmail: preserve(),
      Family__OwnerName: preserve(),
      Family__Name: preserve(),
      SessionKeys__ActiveCertificate: preserve(),
      SessionKeys__CertificateA: preserve(),
      SessionKeys__CertificateB: preserve(),
      SESSION_ACTIVE_A: preserve(),
      SESSION_ACTIVE_B: preserve(),
      SESSION_ROLLOVER_CONFIRMED: preserve(),
      // Preserve legacy slots until the operator has verified recovery.
      SessionKeys__Certificate: preserve(),
      SessionKeys__PreviousCertificate: preserve(),
    },
  });

  return project("Cast Iron and Cursive", {
    variables: { managed: true },
    resources: [frontend, cookbook, photos, api],
  });
});
