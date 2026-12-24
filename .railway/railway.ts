import { defineRailway, github, preserve, project, service } from "railway/iac";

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

  return project("Cast Iron and Cursive", {
    variables: { managed: true },
    resources: [frontend],
  });
});
