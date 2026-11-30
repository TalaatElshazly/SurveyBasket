FROM mcr.microsoft.com/dotnet/sdk:11.0-preview AS build
WORKDIR /src

COPY ["Directory.Build.props", "./"]
COPY ["Directory.Packages.props", "./"]
COPY ["src/SurveyBasket.Domain/SurveyBasket.Domain.csproj", "src/SurveyBasket.Domain/"]
COPY ["src/SurveyBasket.Application/SurveyBasket.Application.csproj", "src/SurveyBasket.Application/"]
COPY ["src/SurveyBasket.Infrastructure/SurveyBasket.Infrastructure.csproj", "src/SurveyBasket.Infrastructure/"]
COPY ["src/SurveyBasket.Api/SurveyBasket.Api.csproj", "src/SurveyBasket.Api/"]

RUN dotnet restore "src/SurveyBasket.Api/SurveyBasket.Api.csproj"

COPY ["src/", "src/"]
WORKDIR "/src/src/SurveyBasket.Api"
RUN dotnet publish "SurveyBasket.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0-preview AS final
WORKDIR /app
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SurveyBasket.Api.dll"]
