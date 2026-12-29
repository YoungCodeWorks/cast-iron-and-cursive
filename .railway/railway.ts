import { bucket, defineRailway, github, postgres, preserve, project, service } from "railway/iac";

export default defineRailway(() => {
  const region = "iad";
  const frontend = service("frontend", {
    source: github("YoungCodeWorks/cast-iron-and-cursive", { branch: "main", checkSuites: true }),
    build: { buildEnvironment: "V3", builder: "DOCKERFILE", dockerfilePath: "release/frontend/Dockerfile" },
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

  return project("Cast Iron and Cursive", {
    variables: { managed: true },
    resources: [frontend, cookbook, bucket("photos", { region })],
  });
});
