.PHONY: build test coverage clean restore

SOLUTION = WcfApplication.sln
COVERAGE_DIR = coverage

# Build all projects
build: restore
	dotnet build $(SOLUTION) --configuration Release --no-restore

# Restore dependencies
restore:
	dotnet restore $(SOLUTION)

# Run tests
test: build
	dotnet test $(SOLUTION) --configuration Release --no-build --verbosity normal

# Run every test project with coverage: Cobertura for the report artifact,
# OpenCover for SonarCloud (sonar.cs.opencover.reportsPaths), one pair of
# files per test project under $(COVERAGE_DIR).
coverage: build
	dotnet test $(SOLUTION) --configuration Release --no-build \
		--collect:"XPlat Code Coverage" \
		--results-directory $(COVERAGE_DIR) \
		-- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=cobertura,opencover

# Clean build artifacts
clean:
	dotnet clean $(SOLUTION) --configuration Release
	dotnet clean $(SOLUTION) --configuration Debug
	rm -rf $(COVERAGE_DIR)
	find . -type d -name "bin" -exec rm -rf {} + 2>/dev/null || true
	find . -type d -name "obj" -exec rm -rf {} + 2>/dev/null || true
