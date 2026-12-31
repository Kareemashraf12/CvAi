# See the Microsoft container docs:
# https://aka.ms/mcr.microsoft.com/dotnet/samples#dockerfiles
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY CvAi.sln ./
COPY src/CvAi.API/CvAi.API.csproj ./src/CvAi.API/
COPY src/CvAi.Application/CvAi.Application.csproj ./src/CvAi.Application/
COPY src/CvAi.Domain/CvAi.Domain.csproj ./src/CvAi.Domain/
COPY src/CvAi.Infrastructure/CvAi.Infrastructure.csproj ./src/CvAi.Infrastructure/
RUN dotnet restore src/CvAi.API/CvAi.API.csproj

COPY . .
RUN dotnet publish src/CvAi.API/CvAi.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5028
ENTRYPOINT ["dotnet", "CvAi.API.dll"]
