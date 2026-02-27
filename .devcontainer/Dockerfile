FROM mcr.microsoft.com/devcontainers/dotnet:8.0

# Install additional tools
RUN apt-get update && export DEBIAN_FRONTEND=noninteractive \
    && apt-get -y install --no-install-recommends \
    git \
    curl \
    wget \
    && apt-get clean -y && rm -rf /var/lib/apt/lists/*

# Install Azure CLI (optional, uncomment if needed)
# RUN curl -sL https://aka.ms/InstallAzureCLIDeb | bash
