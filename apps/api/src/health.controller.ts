import { Controller, Get } from "@nestjs/common";
import { ApiOkResponse, ApiOperation, ApiTags } from "@nestjs/swagger";
import type { ApiHealthResponse } from "@souq-smart/types";

@ApiTags("System")
@Controller()
export class HealthController {
  @Get("health")
  @ApiOperation({ summary: "Check API availability" })
  @ApiOkResponse({
    description: "The API is available.",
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
}
