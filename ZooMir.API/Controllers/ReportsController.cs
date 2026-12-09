using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZooMir.API.Data;

namespace ZooMir.API.Controllers;

[ApiController]
[Authorize(Roles = "Администратор")]
[Route("api/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly ZooRepository repository;

    public ReportsController(ZooRepository repository)
    {
        this.repository = repository;
    }

    [HttpGet("sales")]
    public IActionResult Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        if (!from.HasValue || !to.HasValue)
            return BadRequest(new { message = "Укажите начало и конец периода." });

        return Ok(repository.GetSales(from.Value, to.Value));
    }
}