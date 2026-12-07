import {
  Controller,
  Get,
  ServiceUnavailableException,
} from "@nestjs/common";
import {
  ApiOkResponse,
  ApiOperation,
  ApiResponse,
  ApiTags,
} from "@nestjs/swagger";
import type {
  ApiHealthResponse,
  ApiReadinessErrorResponse,
  ApiReadinessResponse,
} from "@souq-smart/types";
import { PrismaService } from "./database/prisma.service.js";

@ApiTags("System")
@Controller()
export class HealthController {
  constructor(private readonly prisma: PrismaService) {}

  @Get("health")
  @ApiOperation({ summary: "Check API liveness" })
  @ApiOkResponse({
    description: "The API process is running.",
    schema: {
      type: "object",
      properties: {
        status: {
          type: "string",
          enum: ["ok"],
        },
      },
      required: ["status"],
    },
  })
  getHealth(): ApiHealthResponse {
    return { status: "ok" };
  }

  @Get("health/ready")
  @ApiOperation({ summary: "Check API and database readiness" })
  @ApiOkResponse({
    description: "The API and database are ready.",
    schema: {
      type: "object",
      properties: {
        status: {
          type: "string",
          enum: ["ready"],
        },
        checks: {
          type: "object",
          properties: {
            database: {
              type: "string",
              enum: ["connected"],
            },
          },
          required: ["database"],
        },
      },
      required: ["status", "checks"],
    },
  })
  @ApiResponse({
    status: 503,
    description: "The API is running but the database is unavailable.",
    schema: {
      type: "object",
      properties: {
        status: {
          type: "string",
          enum: ["not_ready"],
        },
        checks: {
          type: "object",
          properties: {
            database: {
              type: "string",
              enum: ["disconnected"],
            },
          },
          required: ["database"],
        },
      },
      required: ["status", "checks"],
    },
  })
  async getReadiness(): Promise<ApiReadinessResponse> {
    try {
      await this.prisma.$queryRaw`SELECT 1`;

      return {
        status: "ready",
        checks: {
          database: "connected",
        },
      };
    } catch {
      const errorResponse: ApiReadinessErrorResponse = {
        status: "not_ready",
        checks: {
          database: "disconnected",
        },
      };

      throw new ServiceUnavailableException(errorResponse);
    }
  }
}
