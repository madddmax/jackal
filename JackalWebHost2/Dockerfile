#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ["JackalWebHost2/JackalWebHost2.csproj", "JackalWebHost2/"]
RUN dotnet restore "JackalWebHost2/JackalWebHost2.csproj"
COPY . .
WORKDIR "/src/JackalWebHost2"
RUN dotnet build "JackalWebHost2.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "JackalWebHost2.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "JackalWebHost2.dll"]