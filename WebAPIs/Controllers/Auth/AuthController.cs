using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Services.Auth;

namespace WebAPIs.Controllers.Auth;

// * Sign in, sign out, current session and role switching for all staff
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    // * POST /api/auth/login
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        LoginResponse response = await _authService.LoginAsync(request);
        return Ok(response);
    }

    // * POST /api/auth/logout ends the current session
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public IActionResult Logout()
    {
        string sessionId = CurrentUser.GetSessionId(User);
        _authService.Logout(sessionId);
        return NoContent();
    }

    // * GET /api/auth/me returns the signed-in user and active role
    [HttpGet("me")]
    [ProducesResponseType<SessionInfoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        int userId = CurrentUser.GetUserId(User);
        int? activeUserRoleId = CurrentUser.GetActiveUserRoleId(User);
        SessionInfoResponse info = await _authService.GetSessionInfoAsync(userId, activeUserRoleId);
        return Ok(info);
    }

    // * POST /api/auth/switch-role makes another of the user's active roles current
    [HttpPost("switch-role")]
    [ProducesResponseType<SessionInfoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SwitchRole([FromBody] SwitchRoleRequest request)
    {
        int userId = CurrentUser.GetUserId(User);
        string sessionId = CurrentUser.GetSessionId(User);
        SessionInfoResponse info = await _authService.SwitchRoleAsync(sessionId, userId, request.UserRoleId);
        return Ok(info);
    }
}
