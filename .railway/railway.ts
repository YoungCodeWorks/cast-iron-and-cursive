import { defineRailway, github, postgres, preserve, project, service } from "railway/iac";

export default defineRailway(() => {
  const frontend = service("frontend", {
    source: github("YoungCodeWorks/cast-iron-and-cursive", { branch: "main", checkSuites: true }),
    build: { buildEnvironment: "V3", builder: "DOCKERFILE", dockerfilePath: "release/frontend/Dockerfile" },
    healthcheck: "/health",
    healthcheckTimeout: 60,
    replicas: { "ams": 1 },
    deploy: { sleepApplication: true },
    domains: ["castironandcursive.com"],
    env: { CookbookHost: preserve(), RAILWAY_DOCKERFILE_PATH: preserve() },
  });

  const cookbook = postgres("cookbook", {
    region: "ams",
    volume: { region: "ams", sizeMB: 5000 },
  });

  return project("Cast Iron and Cursive", {
    variables: { managed: true },
    resources: [frontend, cookbook],
  });
});
