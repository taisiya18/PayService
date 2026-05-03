using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(IHttpClientFactory httpClientFactory, ILogger<PaymentsController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [HttpPost("accounts")]
    public async Task<IActionResult> CreateAccount([FromBody] object request)
    {
        var client = _httpClientFactory.CreateClient("PaymentsService");
        var response = await client.PostAsJsonAsync("/api/accounts", request);
        var content = await response.Content.ReadAsStringAsync();
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = content,
            ContentType = "application/json"
        };
    }

    [HttpPost("accounts/{userId}/topup")]
    public async Task<IActionResult> TopUpAccount(Guid userId, [FromBody] object request)
    {
        var client = _httpClientFactory.CreateClient("PaymentsService");
        var response = await client.PostAsJsonAsync($"/api/accounts/{userId}/topup", request);
        var content = await response.Content.ReadAsStringAsync();
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = content,
            ContentType = "application/json"
        };
    }

    [HttpGet("accounts/{userId}/balance")]
    public async Task<IActionResult> GetBalance(Guid userId)
    {
        var client = _httpClientFactory.CreateClient("PaymentsService");
        var response = await client.GetAsync($"/api/accounts/{userId}/balance");
        var content = await response.Content.ReadAsStringAsync();
        return new ContentResult
        {
            StatusCode = (int)response.StatusCode,
            Content = content,
            ContentType = "application/json"
        };
    }
}

