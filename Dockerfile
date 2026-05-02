FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY src/OrderProcessingService/OrderProcessingService.csproj src/OrderProcessingService/
RUN dotnet restore src/OrderProcessingService/OrderProcessingService.csproj

# Copy everything and build
COPY src/ src/
RUN dotnet publish src/OrderProcessingService/OrderProcessingService.csproj -c Release -o /app/publish

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderProcessingService.dll"]
