#!/bin/bash

# 分布式锁测试运行脚本

set -e

# 颜色定义
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
RED='\033[0;31m'
NC='\033[0m' # No Color

echo -e "${GREEN}========================================${NC}"
echo -e "${GREEN}  DistributedLock 测试套件${NC}"
echo -e "${GREEN}========================================${NC}"

# 检查 Azurite 是否运行
echo -e "\n${YELLOW}检查 Azurite 存储模拟器...${NC}"
if ! curl -s http://127.0.0.1:10000/ > /dev/null 2>&1; then
    echo -e "${RED}警告: Azurite 可能未运行。某些测试可能失败。${NC}"
    echo -e "${YELLOW}在 DevContainer 中，Azurite 应该会自动启动。${NC}"
    echo -e "${YELLOW}如果在本地运行，请执行: azurite --silent${NC}"
else
    echo -e "${GREEN}✓ Azurite 正在运行${NC}"
fi

# 进入测试目录
cd /workspace/DistributedLock.Tests

# 运行测试
echo -e "\n${YELLOW}正在运行测试...${NC}"

if [ "$1" == "verbose" ]; then
    echo -e "${YELLOW}详细输出模式${NC}"
    dotnet test --verbosity normal
elif [ "$1" == "coverage" ]; then
    echo -e "${YELLOW}代码覆盖率模式${NC}"
    dotnet test --collect:"XPlat Code Coverage"
elif [ "$1" == "unit" ]; then
    echo -e "${YELLOW}仅运行单元测试${NC}"
    dotnet test --filter "FullyQualifiedName~Tests&FullyQualifiedName!~IntegrationTests&FullyQualifiedName!~ConcurrencyTests&FullyQualifiedName!~PerformanceTests"
elif [ "$1" == "integration" ]; then
    echo -e "${YELLOW}仅运行集成测试${NC}"
    dotnet test --filter "FullyQualifiedName~IntegrationTests"
elif [ "$1" == "concurrency" ]; then
    echo -e "${YELLOW}仅运行并发测试${NC}"
    dotnet test --filter "FullyQualifiedName~ConcurrencyTests"
elif [ "$1" == "performance" ]; then
    echo -e "${YELLOW}仅运行性能测试${NC}"
    dotnet test --filter "FullyQualifiedName~PerformanceTests"
elif [ "$1" == "watch" ]; then
    echo -e "${YELLOW}监视模式 - 文件更改时自动运行测试${NC}"
    dotnet watch test
else
    echo -e "${YELLOW}标准模式 - 运行所有测试${NC}"
    dotnet test
fi

# 检查退出代码
if [ $? -eq 0 ]; then
    echo -e "\n${GREEN}========================================${NC}"
    echo -e "${GREEN}  ✓ 所有测试通过！${NC}"
    echo -e "${GREEN}========================================${NC}"
else
    echo -e "\n${RED}========================================${NC}"
    echo -e "${RED}  ✗ 部分测试失败${NC}"
    echo -e "${RED}========================================${NC}"
    exit 1
fi

echo -e "\n${YELLOW}可用的测试选项:${NC}"
echo -e "  ./run-tests.sh           - 运行所有测试"
echo -e "  ./run-tests.sh verbose   - 详细输出"
echo -e "  ./run-tests.sh coverage  - 生成代码覆盖率"
echo -e "  ./run-tests.sh unit      - 仅单元测试"
echo -e "  ./run-tests.sh integration - 仅集成测试"
echo -e "  ./run-tests.sh concurrency - 仅并发测试"
echo -e "  ./run-tests.sh performance - 仅性能测试"
echo -e "  ./run-tests.sh watch     - 监视模式"
