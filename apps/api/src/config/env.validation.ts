export type NodeEnvironment = "development" | "test" | "production";

export interface AppEnvironment {
  NODE_ENV: NodeEnvironment;
  PORT: number;
  DATABASE_URL: string;
}

const ALLOWED_NODE_ENVIRONMENTS: readonly NodeEnvironment[] = [
  "development",
  "test",
  "production",
];

export function validateEnvironment(
  environment: NodeJS.ProcessEnv,
): AppEnvironment {
  const errors: string[] = [];

  const nodeEnvironment = (environment.NODE_ENV ?? "development").trim();
  if (
    !ALLOWED_NODE_ENVIRONMENTS.includes(
      nodeEnvironment as NodeEnvironment,
    )
  ) {
    errors.push("NODE_ENV must be development, test, or production.");
  }

  const rawPort = environment.PORT ?? "4000";
  const port = Number(rawPort);
  if (!Number.isInteger(port) || port < 1 || port > 65535) {
    errors.push("PORT must be an integer between 1 and 65535.");
  }

  const databaseUrl = environment.DATABASE_URL?.trim();
  if (!databaseUrl) {
    errors.push("DATABASE_URL is required.");
  } else {
    try {
      const parsedUrl = new URL(databaseUrl);
      if (
        !["postgres:", "postgresql:"].includes(parsedUrl.protocol) ||
        !parsedUrl.hostname ||
        parsedUrl.pathname.length <= 1
      ) {
        errors.push(
          "DATABASE_URL must be a valid PostgreSQL connection URL with a database name.",
        );
      }
    } catch {
      errors.push("DATABASE_URL must be a valid PostgreSQL connection URL.");
    }
  }

  
if (errors.length > 0) {
  throw new Error(
    `Invalid environment configuration:\n- ${errors.join("\n- ")}`,
  );
}


  return {
    NODE_ENV: nodeEnvironment as NodeEnvironment,
    PORT: port,
    DATABASE_URL: databaseUrl as string,
  };
}
