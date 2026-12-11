using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Features.Files;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The three accepted file routes (PA-55…PA-57). They validate and isolate correctly, and the
/// signed-URL step fails closed with `503 STORAGE_NOT_CONFIGURED` until a provider is chosen.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/files")]
public sealed class FilesController(IMediator mediator) : ControllerBase
{
    [HttpPost("uploads")]
    [ProducesResponseType(typeof(DeclareUploadResult), StatusCodes.Status201Created)]
    public async Task<ActionResult<DeclareUploadResult>> DeclareUpload(
        DeclareUploadRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new DeclareUploadCommand(request.Purpose, request.FileName, request.MimeType, request.SizeBytes, request.Checksum),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("uploads/{id:guid}/complete")]
    [ProducesResponseType(typeof(FileAssetDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FileAssetDto>> CompleteUpload(
        Guid id,
        CompleteUploadRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new CompleteUploadCommand(id, request?.Checksum, request?.SizeBytes),
            cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(FileAssetDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FileAssetDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetFileAssetQuery(id), cancellationToken));
}

public sealed record DeclareUploadRequest(
    string Purpose,
    string FileName,
    string MimeType,
    long SizeBytes,
    string? Checksum);

public sealed record CompleteUploadRequest(string? Checksum, long? SizeBytes);
