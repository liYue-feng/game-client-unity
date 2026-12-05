Describe 'ink art pipeline' {
    It 'runs ink postprocess, lint, and contact sheet unit tests' {
        $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
        Push-Location $root
        try {
            python -m unittest tools.art.tests.test_ink_postprocess tools.art.tests.test_ink_lint tools.art.tests.test_contact_sheet
            $LASTEXITCODE | Should Be 0
        }
        finally {
            Pop-Location
        }
    }
}
