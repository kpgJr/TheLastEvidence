<#
  Télécharge depuis Poly Haven (licence CC0) les assets du décor en version 2K, prêts pour Unity
  (FBX + textures PNG/JPG au lieu des .blend 4K du dossier Textures/, qui exigent Blender).
  Usage (PowerShell, à la racine du projet) :  powershell -ExecutionPolicy Bypass -File Tools\TelechargerDecor.ps1
  Relançable : les fichiers déjà présents sont ignorés. Écrit Tools\polyhaven_credits.csv pour CREDITS.md.
#>
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$dossierModeles = Join-Path $racine 'Assets\Art\Decor\Modeles'
$dossierSurfaces = Join-Path $racine 'Assets\Art\Decor\Surfaces'

# Modèles retenus (voir RAPPORT_DECOR.md §5). Les 24 premiers viennent du dossier Textures/, les suivants complètent les manques.
$modeles = @(
  'Television_01','metal_office_desk','vintage_wooden_drawer_01','painted_wooden_cabinet','mid_century_lounge_chair',
  'plastic_monobloc_chair_01','sofa_03','desk_lamp_arm_01','vintage_grandfather_clock_01','fancy_picture_frame_01',
  'postcard_set_01','office_notepads','cigarette_case','ceramic_vase_02','wine_bottles_01','book_encyclopedia_set_01',
  'cardboard_box_01','plastic_crate_03','wooden_ladder','metal_tool_chest','power_box_01','plastic_bottle_gallon',
  'street_lamp_02','old_bed_frame',
  'steel_frame_shelves_01','wooden_bookshelf_worn','modern_arm_chair_01','potted_plant_04'
)
# Textures de surface : 2 du dossier Textures/, 6 pour les manques (murs, plafond, moquette, carrelage, béton).
$surfaces = @('plank_flooring_02','stone_block_wall','beige_wall_001','ceiling_interior',
  'dirty_carpet','floor_tiles_06','concrete_floor_worn_001')

function Get-Fichier($url, $dest) {
  if (Test-Path $dest) { return }
  New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
  Invoke-WebRequest $url -OutFile "$dest.part" -UseBasicParsing
  Move-Item "$dest.part" $dest
}

$credits = @()
foreach ($id in $modeles) {
  $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id"
  $info = Invoke-RestMethod "https://api.polyhaven.com/info/$id"
  $fbx = $f.fbx.'2k'.fbx
  $dest = Join-Path $dossierModeles $id
  Get-Fichier $fbx.url (Join-Path $dest "$id.fbx")
  foreach ($p in $fbx.include.PSObject.Properties) {
    $url = $p.Value.url; $nom = $p.Name
    if ($nom -like '*.exr') {  # EXR (HDR, lourd) -> la même map en PNG
      $url = $url -replace '/exr/2k/', '/png/2k/' -replace '\.exr$', '.png'
      $nom = $nom -replace '\.exr$', '.png'
    }
    Get-Fichier $url (Join-Path $dest $nom)
  }
  $credits += [pscustomobject]@{ id=$id; type='modèle'; nom=$info.name; auteurs=(($info.authors.PSObject.Properties.Name) -join ', ') }
  Write-Host "OK modèle $id"
}
foreach ($id in $surfaces) {
  $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id"
  $info = Invoke-RestMethod "https://api.polyhaven.com/info/$id"
  $dest = Join-Path $dossierSurfaces $id
  Get-Fichier $f.Diffuse.'2k'.jpg.url (Join-Path $dest "${id}_diff_2k.jpg")
  Get-Fichier $f.nor_gl.'2k'.png.url (Join-Path $dest "${id}_nor_gl_2k.png")
  Get-Fichier $f.arm.'2k'.png.url (Join-Path $dest "${id}_arm_2k.png")   # R = AO, G = roughness, B = metal
  $credits += [pscustomobject]@{ id=$id; type='texture'; nom=$info.name; auteurs=(($info.authors.PSObject.Properties.Name) -join ', ') }
  Write-Host "OK surface $id"
}
$credits | Export-Csv (Join-Path $PSScriptRoot 'polyhaven_credits.csv') -NoTypeInformation -Encoding UTF8
Write-Host "Terminé."
