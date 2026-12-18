param($dir)
$ErrorActionPreference='Stop'
$w = New-Object -ComObject Word.Application
try {
  $w.Visible=$false; $w.DisplayAlerts=0
  $doc=$w.Documents.Open("$dir\bruto.docx",$false,$false,$false)
  foreach($t in $doc.TablesOfContents){ $t.Update() }
  $doc.Repaginate(); foreach($t in $doc.TablesOfContents){ $t.UpdatePageNumbers() }
  $doc.SaveAs([ref]"$dir\final.docx",[ref]16)
  $doc.ExportAsFixedFormat("$dir\final.pdf",17)
  "paginas: " + $doc.ComputeStatistics(2)
  $doc.Close([ref]$false)
} catch { "ERRO: " + $_.Exception.Message + " linha " + $_.InvocationInfo.ScriptLineNumber } finally { $w.Quit([ref]$false); [void][Runtime.InteropServices.Marshal]::ReleaseComObject($w) }
