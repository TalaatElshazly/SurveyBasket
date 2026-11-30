using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SurveyBasket.Api.Common;
using SurveyBasket.Application.Features.Questions;
using SurveyBasket.Application.Features.Questions.Contracts;
using SurveyBasket.Domain.Constants;

namespace SurveyBasket.Api.Controllers;

[ApiController]
[Route("api/polls/{pollId:int}/[controller]")]
[EnableRateLimiting(RateLimitPolicies.ApiBucket)]
public sealed class QuestionsController(ISender sender) : ControllerBase
{
    [HttpGet("")]
    [HasPermission(Permissions.GetQuestions)]
    public async Task<IActionResult> GetAll(
        [FromRoute] int pollId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetQuestionsQuery(pollId, search), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }

    [HttpGet("{id:int}")]
    [HasPermission(Permissions.GetQuestions)]
    public async Task<IActionResult> Get(
        [FromRoute] int pollId,
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetQuestionByIdQuery(pollId, id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }

    [HttpPost("")]
    [HasPermission(Permissions.AddQuestions)]
    public async Task<IActionResult> Create(
        [FromRoute] int pollId,
        [FromBody] QuestionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateQuestionCommand(pollId, request.Content, request.Answers),
            cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { pollId, id = result.Value.Id }, result.Value)
            : result.ToProblem();
    }

    [HttpPut("{id:int}")]
    [HasPermission(Permissions.UpdateQuestions)]
    public async Task<IActionResult> Update(
        [FromRoute] int pollId,
        [FromRoute] int id,
        [FromBody] QuestionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateQuestionCommand(pollId, id, request.Content, request.Answers),
            cancellationToken);

        return result.IsSuccess ? NoContent() : result.ToProblem();
    }

    [HttpPut("{id:int}/toggle-status")]
    [HasPermission(Permissions.UpdateQuestions)]
    public async Task<IActionResult> ToggleStatus(
        [FromRoute] int pollId,
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ToggleQuestionStatusCommand(pollId, id), cancellationToken);
        return result.IsSuccess ? NoContent() : result.ToProblem();
    }
}
