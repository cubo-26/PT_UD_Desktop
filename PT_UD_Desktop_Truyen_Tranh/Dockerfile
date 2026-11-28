FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["PT_UD_Desktop_Truyen_Tranh/PT_UD_Desktop_Truyen_Tranh.csproj", "PT_UD_Desktop_Truyen_Tranh/"]
RUN dotnet restore "PT_UD_Desktop_Truyen_Tranh/PT_UD_Desktop_Truyen_Tranh.csproj"
COPY . .
WORKDIR "/src/PT_UD_Desktop_Truyen_Tranh"
RUN dotnet build "./PT_UD_Desktop_Truyen_Tranh.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./PT_UD_Desktop_Truyen_Tranh.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PT_UD_Desktop_Truyen_Tranh.dll"]
