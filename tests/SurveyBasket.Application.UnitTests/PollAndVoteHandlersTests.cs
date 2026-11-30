using FluentAssertions;
using FluentValidation;
using Mapster;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SurveyBasket.Application.Behaviors;
using SurveyBasket.Application.Common.Mapping;
using SurveyBasket.Application.Features.Polls;
using SurveyBasket.Application.Features.Polls.Contracts;
using SurveyBasket.Application.Features.Questions;
using SurveyBasket.Application.Features.Votes;
using SurveyBasket.Application.Features.Votes.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Application.UnitTests;

public sealed class PollAndVoteHandlersTests
{
    private readonly IPollRepository _pollRepository = Substitute.For<IPollRepository>();
    private readonly IQuestionRepository _questionRepository = Substitute.For<IQuestionRepository>();
    private readonly IVoteRepository _voteRepository = Substitute.For<IVoteRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly HybridCache _cache = Substitute.For<HybridCache>();

    public PollAndVoteHandlersTests()
    {
        TypeAdapterConfig.GlobalSettings.Scan(typeof(MappingConfigurations).Assembly);
    }

    [Fact]
    public async Task CreatePollCommandHandler_WhenTitleExists_ShouldReturnDuplicatedTitleConflict()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var command = new CreatePollCommand("Tech Survey", "Summary text", today, today.AddDays(7));
        _pollRepository.ExistsByTitleAsync(command.Title, null, Arg.Any<CancellationToken>()).Returns(true);

        var handler = new CreatePollCommandHandler(_pollRepository, _unitOfWork, _cache);
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PollErrors.DuplicatedTitle);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreatePollCommandHandler_WhenValid_ShouldPersistAndReturnPollResponse()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var command = new CreatePollCommand("Tech Survey 2027", "Great summary", today, today.AddDays(10));
        _pollRepository.ExistsByTitleAsync(command.Title, null, Arg.Any<CancellationToken>()).Returns(false);

        var handler = new CreatePollCommandHandler(_pollRepository, _unitOfWork, _cache);
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Title.Should().Be("Tech Survey 2027");
        result.Value.EndsAt.Should().Be(today.AddDays(10));
        await _pollRepository.Received(1).AddAsync(Arg.Any<Poll>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitVoteCommandHandler_WhenUserAlreadyVoted_ShouldReturnDuplicatedVoteConflict()
    {
        _voteRepository.HasUserVotedAsync(1, "user-1", Arg.Any<CancellationToken>()).Returns(true);

        var handler = new SubmitVoteCommandHandler(_pollRepository, _questionRepository, _voteRepository, _unitOfWork);
        var result = await handler.Handle(
            new SubmitVoteCommand(1, "user-1", [new VoteAnswerRequest(10, 100)]),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(VoteErrors.DuplicatedVote);
    }

    [Fact]
    public async Task SubmitVoteCommandHandler_WhenAnswersMatchActiveQuestions_ShouldPersistVote()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        _voteRepository.HasUserVotedAsync(1, "user-1", Arg.Any<CancellationToken>()).Returns(false);
        _pollRepository.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(new Poll
        {
            Id = 1,
            Title = "Active Poll",
            Summary = "Summary",
            IsPublished = true,
            StartsAt = today.AddDays(-1),
            EndsAt = today.AddDays(2)
        });

        _questionRepository.GetActiveByPollIdReadOnlyAsync(1, Arg.Any<CancellationToken>())
            .Returns(new List<Question>
            {
                new()
                {
                    Id = 10,
                    PollId = 1,
                    Content = "Favorite runtime?",
                    IsActive = true,
                    Answers =
                    [
                        new Answer { Id = 100, Content = ".NET 11", IsActive = true },
                        new Answer { Id = 101, Content = "Node.js", IsActive = true }
                    ]
                }
            });

        var handler = new SubmitVoteCommandHandler(_pollRepository, _questionRepository, _voteRepository, _unitOfWork);
        var result = await handler.Handle(
            new SubmitVoteCommand(1, "user-1", [new VoteAnswerRequest(10, 100)]),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _voteRepository.Received(1).AddAsync(Arg.Any<Vote>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidationBehavior_WhenCommandIsInvalid_ShouldShortCircuitAndReturnValidationError()
    {
        var validators = new IValidator<CreateQuestionCommand>[]
        {
            new CreateQuestionCommandValidator()
        };

        var behavior = new ValidationBehavior<CreateQuestionCommand, Result<Features.Questions.Contracts.QuestionResponse>>(validators);
        var invalidCommand = new CreateQuestionCommand(1, "Hi", ["OnlyOneAnswer"]);

        var nextCalled = false;
        var result = await behavior.Handle(
            invalidCommand,
            _ =>
            {
                nextCalled = true;
                return Task.FromResult(Result.Success<Features.Questions.Contracts.QuestionResponse>(null!));
            },
            CancellationToken.None);

        nextCalled.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ValidationError>();
        ((ValidationError)result.Error).Errors.Should().HaveCountGreaterThanOrEqualTo(2);
    }
}
