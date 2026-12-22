# Giai đoạn 1: sao chép .sln/.csproj trước để tận dụng cache khi restore rồi publish bản Release
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY EduHub.sln ./
COPY EduHub.Domain/EduHub.Domain.csproj EduHub.Domain/
COPY EduHub.Application/EduHub.Application.csproj EduHub.Application/
COPY EduHub.Infrastructure/EduHub.Infrastructure.csproj EduHub.Infrastructure/
COPY EduHub.API/EduHub.API.csproj EduHub.API/
COPY EduHub.Tests/EduHub.Tests.csproj EduHub.Tests/

RUN dotnet restore EduHub.sln

COPY . .
RUN dotnet publish EduHub.API/EduHub.API.csproj -c Release -o /app/publish --no-restore

# Giai đoạn 2: chỉ giữ runtime Alpine và chạy bằng user không phải root để giảm dung lượng và bề mặt tấn công
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

COPY --from=build /app/publish ./

USER $APP_UID

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "EduHub.API.dll"]
