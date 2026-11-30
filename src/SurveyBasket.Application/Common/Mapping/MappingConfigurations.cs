using Mapster;
using SurveyBasket.Application.Features.Polls.Contracts;
using SurveyBasket.Application.Features.Questions.Contracts;
using SurveyBasket.Domain.Entities;

namespace SurveyBasket.Application.Common.Mapping;

public sealed class MappingConfigurations : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Poll, PollResponse>();

        config.NewConfig<Answer, AnswerResponse>();

        config.NewConfig<Question, QuestionResponse>()
            .Map(dest => dest.Answers, src => src.Answers.Where(a => a.IsActive).ToList());
    }
}
