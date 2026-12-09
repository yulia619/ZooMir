using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZooMir.API.Data;
using ZooMir.API.Models;

namespace ZooMir.API.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly ZooRepository repository;

    public ProductsController(ZooRepository repository)
    {
        this.repository = repository;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult GetAll([FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] int? manufacturerId, [FromQuery] decimal? minPrice, [FromQuery] decimal? maxPrice, [FromQuery] string? sort)
    {
        return Ok(repository.GetProducts(search, categoryId, manufacturerId, minPrice, maxPrice, sort, User.IsInRole("Администратор")));
    }

    [AllowAnonymous]
    [HttpGet("{id:int:min(1)}")]
    public IActionResult GetById(int id)
    {
        return Ok(repository.GetProduct(id, User.IsInRole("Администратор")));
    }

    [Authorize(Roles = "Администратор")]
    [HttpGet("directories")]
    public IActionResult Directories()
    {
        return Ok(repository.GetDirectories());
    }

    [Authorize(Roles = "Администратор")]
    [HttpPost]
    public IActionResult Create([FromBody] ProductRequest request)
    {
        int id = repository.CreateProduct(request);

        return CreatedAtAction(nameof(GetById), new { id }, repository.GetProduct(id, true));
    }

    [Authorize(Roles = "Администратор")]
    [HttpPut("{id:int:min(1)}")]
    public IActionResult Update(int id, [FromBody] ProductRequest request)
    {
        repository.UpdateProduct(id, request);

        return Ok(repository.GetProduct(id, true));
    }

    [Authorize(Roles = "Администратор")]
    [HttpDelete("{id:int:min(1)}")]
    public IActionResult Delete(int id)
    {
        repository.DeactivateProduct(id);

        return NoContent();
    }
}