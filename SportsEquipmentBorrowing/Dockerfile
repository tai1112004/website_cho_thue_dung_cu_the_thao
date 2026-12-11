FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["SportsEquipmentBorrowing/SportsEquipmentBorrowing.csproj", "SportsEquipmentBorrowing/"]
RUN dotnet restore "SportsEquipmentBorrowing/SportsEquipmentBorrowing.csproj"

COPY . .
WORKDIR "/src/SportsEquipmentBorrowing"
RUN dotnet publish "SportsEquipmentBorrowing.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Font support for QuestPDF in Linux container
RUN apt-get update && apt-get install -y --no-install-recommends fontconfig fonts-liberation && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
RUN mkdir -p /app/wwwroot/uploads/equipments /app/wwwroot/uploads/avatars

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "SportsEquipmentBorrowing.dll"]
