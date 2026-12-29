# 合并 LoRA -> HF -> GGUF f16 -> q4_k_m / q2_k
# 用法: powershell -File export_gguf.ps1 -Adapter E:\qwen_ft_work\out_tiny\adapter_final
param(
    [string]$Adapter = "E:\qwen_ft_work\out_tiny\adapter_final",
    [string]$Base = "E:\qwen_ft_work\models\Qwen2.5-0.5B-Instruct",
    [string]$OutDir = "E:\qwen_ft_work\export"
)
$ErrorActionPreference = "Stop"
$py = "E:\qwen_ft_work\venv\Scripts\python.exe"
$cmds = "E:\qwen_ft_work\llama_cpp\bin"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$merged = Join-Path $OutDir "merged"
$f16 = Join-Path $OutDir "ft-f16.gguf"

& $py "E:\diangongUnity\finetune\merge_lora.py" --base $Base --adapter $Adapter --out $merged
if ($LASTEXITCODE -ne 0) { throw "merge_lora failed" }

& $py "E:\qwen_ft_work\llama_git\convert_hf_to_gguf.py" $merged --outfile $f16 --outtype f16
if ($LASTEXITCODE -ne 0) { throw "convert_hf_to_gguf failed" }

& "$cmds\llama-quantize.exe" $f16 (Join-Path $OutDir "ft-q4_k_m.gguf") Q4_K_M
if ($LASTEXITCODE -ne 0) { throw "quantize Q4_K_M failed" }

& "$cmds\llama-quantize.exe" $f16 (Join-Path $OutDir "ft-q2_k.gguf") Q2_K
if ($LASTEXITCODE -ne 0) { throw "quantize Q2_K failed" }

Get-ChildItem $OutDir -Filter "*.gguf" | Select-Object Name, @{N='MB';E={[math]::Round($_.Length/1MB,1)}}
