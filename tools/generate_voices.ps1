$ErrorActionPreference = "Stop"
$python = (Get-Command python -ErrorAction Stop).Source
$script = Join-Path $PSScriptRoot "generate_female_voices.py"
& $python $script
if ($LASTEXITCODE -ne 0)
{
    Write-Warning "Edge TTS failed, falling back to local Microsoft Huihui Desktop."
    Add-Type -AssemblyName System.Speech
    $voiceDirectory = Join-Path $PSScriptRoot "..\artifacts\audio-source"
    New-Item -ItemType Directory -Path $voiceDirectory -Force | Out-Null
    $synthesizer = New-Object System.Speech.Synthesis.SpeechSynthesizer
    $synthesizer.SelectVoice("Microsoft Huihui Desktop")
    $synthesizer.Rate = 0
    $synthesizer.Volume = 100
    try
    {
        $phrases = @{
            peng = "碰"
            kong = "杠"
            hu = "胡了"
            selfdraw = "自摸"
            drawround = "流局"
        }
        $numbers = @("一", "二", "三", "四", "五", "六", "七", "八", "九")
        $suits = @{ m = "万"; p = "筒"; s = "条" }
        foreach ($suit in $suits.Keys)
        {
            for ($index = 0; $index -lt 9; $index++)
            {
                $phrases["tile-" + $suit + ($index + 1)] = $numbers[$index] + $suits[$suit]
            }
        }
        $honors = @("东风", "南风", "西风", "北风", "白板", "发财", "红中")
        for ($index = 0; $index -lt 7; $index++)
        {
            $phrases["tile-z" + ($index + 1)] = $honors[$index]
        }
        foreach ($name in $phrases.Keys)
        {
            $path = Join-Path $voiceDirectory ($name + ".wav")
            $synthesizer.SetOutputToWaveFile($path)
            $synthesizer.Speak($phrases[$name])
            $synthesizer.SetOutputToNull()
        }
    }
    finally
    {
        $synthesizer.Dispose()
    }
}