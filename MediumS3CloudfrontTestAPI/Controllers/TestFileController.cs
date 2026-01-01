using MediatR;
using MediumS3CloudfrontTestAPI.Handlers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediumS3CloudfrontTestAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TestFileController(IMediator mediator) : ControllerBase
{

    [HttpPost("upload")]
    public async Task<IActionResult> Upload([FromForm] UploadTestFileCommand command) => Ok(await mediator.Send(command));
}
