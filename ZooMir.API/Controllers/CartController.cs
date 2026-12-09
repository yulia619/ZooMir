using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZooMir.API.Data;
using ZooMir.API.Models;

namespace ZooMir.API.Controllers;

[ApiController]
[Authorize(Roles = "Покупатель")]
[Route("api/cart")]
public sealed class CartController : ControllerBase
{
    private readonly ZooRepository repository;

    public CartController(ZooRepository repository)
    {
        this.repository = repository;
    }

    private int UserID => int.Parse(User.FindFirst("sub")!.Value);

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(repository.GetCart(UserID));
    }

    [HttpPost]
    public IActionResult Add([FromBody] CartRequest request)
    {
        repository.ChangeCart(UserID, request.ProductID, request.Quantity, true);

        return Ok(repository.GetCart(UserID));
    }

    [HttpPut("{productId:int:min(1)}")]
    public IActionResult Update(int productId, [FromBody] QuantityRequest request)
    {
        repository.ChangeCart(UserID, productId, request.Quantity, false);

        return Ok(repository.GetCart(UserID));
    }

    [HttpDelete("{productId:int:min(1)}")]
    public IActionResult Remove(int productId)
    {
        repository.RemoveCartItem(UserID, productId);

        return NoContent();
    }

    [HttpDelete]
    public IActionResult Clear()
    {
        repository.ClearCart(UserID);

        return NoContent();
    }
}