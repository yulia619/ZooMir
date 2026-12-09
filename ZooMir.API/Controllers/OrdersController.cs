using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZooMir.API.Data;
using ZooMir.API.Models;

namespace ZooMir.API.Controllers;

[ApiController]
[Authorize(Roles = "Администратор,Покупатель")]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly ZooRepository repository;

    public OrdersController(ZooRepository repository)
    {
        this.repository = repository;
    }

    private int UserID => int.Parse(User.FindFirst("sub")!.Value);

    [Authorize(Roles = "Покупатель")]
    [HttpPost]
    [HttpPost("create")]
    public IActionResult Create([FromBody] OrderRequest request)
    {
        int id = repository.CreateOrder(UserID, request);

        return CreatedAtAction(nameof(GetById), new { id }, new
        {
            orderID = id,
            message = "Заказ успешно оформлен."
        });
    }

    [Authorize(Roles = "Покупатель")]
    [HttpGet("my")]
    public IActionResult My()
    {
        return Ok(repository.GetMyOrders(UserID));
    }

    [HttpGet("{id:int:min(1)}")]
    public IActionResult GetById(int id)
    {
        return Ok(repository.GetOrder(id, UserID, User.IsInRole("Администратор")));
    }

    [Authorize(Roles = "Администратор")]
    [HttpGet]
    public IActionResult GetAll([FromQuery] string? search, [FromQuery] int? statusId)
    {
        return Ok(repository.GetAllOrders(search, statusId));
    }

    [Authorize(Roles = "Администратор")]
    [HttpGet("statuses")]
    public IActionResult Statuses()
    {
        return Ok(repository.GetStatuses());
    }

    [Authorize(Roles = "Администратор")]
    [HttpPut("{id:int:min(1)}/status")]
    public IActionResult UpdateStatus(int id, [FromBody] StatusRequest request)
    {
        repository.UpdateOrderStatus(id, request.StatusID);

        return Ok(new
        {
            orderID = id,
            statusID = request.StatusID,
            message = "Статус заказа изменён."
        });
    }
}