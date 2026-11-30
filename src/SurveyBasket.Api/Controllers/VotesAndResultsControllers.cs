using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SurveyBasket.Api.Common;
using SurveyBasket.Application.Features.Results;
using SurveyBasket.Application.Features.Votes;
using SurveyBasket.Application.Features.Votes.Contracts;
using SurveyBasket.Domain.Constants;

namespace SurveyBasket.Api.Controllers;

[ApiController]
[Route("api/polls/{pollId:int}/[controller]")]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.Concurrency)]
public sealed class VotesController(ISender sender) : ControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> StartVoting([FromRoute] int pollId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await sender.Send(new GetAvailableQuestionsForVotingQuery(pollId, userId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }

    [HttpPost("")]
    public async Task<IActionResult> SubmitVote(
        [FromRoute] int pollId,
        [FromBody] VoteRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await sender.Send(new SubmitVoteCommand(pollId, userId, request.Answers), cancellationToken);
        return result.IsSuccess ? Created() : result.ToProblem();
    }
}

[ApiController]
[Route("api/polls/{pollId:int}/[controller]")]
[HasPermission(Permissions.Results)]
[EnableRateLimiting(RateLimitPolicies.ApiBucket)]
public sealed class ResultsController(ISender sender) : ControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> GetPollVotes([FromRoute] int pollId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPollVotesQuery(pollId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }

    [HttpGet("votes-per-day")]
    public async Task<IActionResult> GetVotesPerDay([FromRoute] int pollId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetVotesPerDayQuery(pollId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }

    [HttpGet("votes-per-question")]
    public async Task<IActionResult> GetVotesPerQuestion([FromRoute] int pollId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetVotesPerQuestionQuery(pollId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToProblem();
    }
}
