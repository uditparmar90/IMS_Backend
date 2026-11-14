using IMS_Backend.DBCommection;
using IMS_Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace IMS_Backend.Controllers
{
    public class CartProdTDO
    {
        public int id { get; set; }
        public required string name { get; set; }
        public int prodId { get; set; }
        public int price { get; set; }
        public int quantity { get; set; }
    }

    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class TransactionsController(MyApplicationDB context) : ControllerBase
    {
        readonly MyApplicationDB _context = context;

        [HttpGet("GetAll")]
        public IActionResult GetAll()
        {
            if (!TryGetUserId(out int userId))
                return Unauthorized();

            var sales = _context.transactions
                .Where(t => t.UserId == userId)
                .OrderByDescending(t => t.tran_Date)
                .Select(t => new
                {
                    t.ID,
                    t.prodId,
                    t.name,
                    t.quantity,
                    t.price,
                    t.Original_Cost,
                    t.tran_Date
                })
                .ToList();

            return Ok(sales);
        }

        [HttpPost("Insert")]
        public IActionResult Insert([FromBody] List<CartProdTDO> check)
        {
            if (!TryGetUserId(out int userId))
                return Unauthorized();

            if (check == null || check.Count == 0)
                return BadRequest(new { message = "Cart is empty." });

            using var dbTx = _context.Database.BeginTransaction();
            try
            {
                foreach (var item in check)
                {
                    if (item.quantity <= 0)
                    {
                        dbTx.Rollback();
                        return BadRequest(new { message = "Quantity must be greater than zero." });
                    }

                    var productId = item.id > 0 ? item.id : item.prodId;
                    var product = _context.Products.FirstOrDefault(p =>
                        p.Id == productId && p.UserId == userId);

                    if (product == null)
                    {
                        dbTx.Rollback();
                        return NotFound(new { message = $"Product {item.name} not found." });
                    }

                    var currentQty = product.Quantity ?? 0;
                    if (currentQty < item.quantity)
                    {
                        dbTx.Rollback();
                        return Conflict(new { message = $"Insufficient stock for {product.Name}." });
                    }

                    product.Quantity = currentQty - item.quantity;
                    _context.transactions.Add(new Transactions
                    {
                        name = product.Name,
                        UserId = userId,
                        prodId = product.Id,
                        price = product.Price,
                        quantity = item.quantity,
                        Original_Cost = product.Original_Cost,
                        tran_Date = DateTime.UtcNow
                    });
                }

                _context.SaveChanges();
                dbTx.Commit();
                return Ok(new { message = "Sale completed." });
            }
            catch
            {
                dbTx.Rollback();
                return StatusCode(500, new { message = "Failed to complete sale." });
            }
        }

        bool TryGetUserId(out int userId)
        {
            var strUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(strUserId))
            {
                userId = 0;
                return false;
            }

            userId = Convert.ToInt32(strUserId);
            return true;
        }
    }
}
