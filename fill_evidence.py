from copy import copy
from pathlib import Path
import openpyxl

path = Path('PBT9_Evidenca_Praktike_Testim_Debugging (1).xlsx')
wb = openpyxl.load_workbook(path)

source_note = 'Rezultat i raportuar nga përdoruesi; loja nuk u hap dhe nuk u verifikua në mënyrë të pavarur.'

# Test Plan: record the reported outcome without inventing build, tester, or evidence links.
ws = wb['Test Plan']
tests = [
    ['TP-01', 'Lëvizja e personazhit', 'Pa dhënë', 'Lojë në gjendjen e zakonshme', 'Lëviz personazhin në drejtimet e testuara', 'Personazhi lëviz siç pritet', 'Lëvizja funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-02', 'Kërcimi', 'Pa dhënë', 'Personazhi qëndron në sipërfaqe të ecshme', 'Shtyp komandën e kërcimit', 'Personazhi kërcen dhe kthehet në lojë', 'Kërcimi funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-03', 'Mbledhja e pikëve të kristaleve', 'Pa dhënë', 'Kristale të mbledhshme janë të pranishme', 'Lëviz personazhin te kristalet', 'Kristalet mblidhen dhe pikët përditësohen', 'Mbledhja dhe pikët funksionojnë siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-04', 'Humbja e lojës', 'Pa dhënë', 'Lojë aktive', 'Kryej kushtin e humbjes', 'Loja shfaq gjendjen e humbjes siç pritet', 'Testimi i humbjes funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-05', 'Pllakat lëvizëse', 'Pa dhënë', 'Personazhi pranë pllakës lëvizëse', 'Hip mbi pllakë dhe vëzhgo lëvizjen', 'Pllaka lëviz dhe personazhi sillet siç pritet', 'Pllakat lëvizëse funksionojnë siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-06', 'Përplasja me pemët', 'Pa dhënë', 'Personazhi afrohet te pema', 'Lëviz personazhin drejt pemës', 'Personazhi nuk kalon përmes pengesës', 'Përplasja me pemët funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-07', 'Përplasja me murin', 'Pa dhënë', 'Personazhi afrohet te muri', 'Lëviz personazhin drejt murit', 'Personazhi ndalet te muri', 'Përplasja me murin funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
    ['TP-08', 'Përplasja me disa gurë - testi fillestar', 'Pa dhënë', 'Personazhi afrohet te gurët ku shfaqet problemi', 'Lëviz personazhin drejt gurëve të testuar', 'Personazhi ndalet në sipërfaqen e gurëve', 'Personazhi futet brenda disa gurëve', 'FAIL', 'Sipas përdoruesit', source_note],
    ['TP-09', 'Përplasja me disa gurë - retest pas rregullimit', 'Pa dhënë', 'Rregullimi i collision-it është aplikuar', 'Përsërit skenarin e TP-08 te gurët përkatës', 'Personazhi ndalet në sipërfaqe dhe nuk depërton', 'Pas rregullimit, retest-i funksionon siç pritet', 'PASS', 'Sipas përdoruesit', source_note],
]
for row_idx, row in enumerate(tests, 5):
    for col_idx, value in enumerate(row, 1):
        ws.cell(row_idx, col_idx).value = value

# Bug Backlog: only the one defect explicitly described by the user.
ws = wb['Bug Backlog']
bug = ['BUG-01', 'BUG', 'Personazhi futet brenda disa gurëve gjatë përplasjes', 'Përplasjet / Collision', 'Pa dhënë', 'Personazhi afrohet te gurët ku është vërejtur simptoma', '1. Afro personazhin te guri. 2. Lëviz drejt tij. 3. Përsërit në disa gurë.', 'Personazhi duhet të ndalet në sipërfaqen e gurit.', 'Testi fillestar: personazhi depërton në disa gurë. Pas rregullimit, retest-i kalon.', 'HIGH', 'P1', source_note, 'Pa caktuar', 'VERIFIED', 'Sipas përdoruesit']
for col_idx, value in enumerate(bug, 1):
    ws.cell(5, col_idx).value = value

# No fix or retest was reported; leave the evidence rows blank and state the current disposition.
ws = wb['Fix Evidence']
ws['A5'] = 'BUG-01'
fix = ['BUG-01', 'Shkaku teknik në kod nuk është specifikuar; simptoma ishte depërtimi i personazhit në disa gurë.', 'Testi fillestar dështoi (TP-08); përdoruesi raporton se rregullimi u aplikua dhe retest-i kaloi (TP-09).', 'Rregulluar sipas raportimit të përdoruesit; commit ID nuk është dhënë.', 'Pa dhënë', 'Përsërit përplasjen me gurët e TP-08 pas rregullimit.', 'PASS - personazhi nuk futet më brenda gurëve, sipas raportimit.', 'Sipas përdoruesit', 'JO', 'REG-08', 'VERIFIED']
for col_idx, value in enumerate(fix, 1):
    ws.cell(5, col_idx).value = value

# Record a scoped regression check from the user's report, without claiming a build or evidence artifact.
ws = wb['Regression']
regressions = [
    ('REG-01', 'Lëvizja e personazhit', 'Kontrollo lëvizjen e personazhit në drejtimet e testuara.', 'Lëvizja funksionon siç pritet.'),
    ('REG-02', 'Kërcimi', 'Kryej kërcimin dhe vëzhgo kthimin në lojë.', 'Kërcimi funksionon siç pritet.'),
    ('REG-03', 'Mbledhja e kristaleve dhe pikët', 'Mblidh kristalet dhe kontrollo pikët.', 'Kristalet mblidhen dhe pikët përditësohen.'),
    ('REG-04', 'Humbja e lojës', 'Kryej kushtin e humbjes.', 'Gjendja e humbjes funksionon siç pritet.'),
    ('REG-05', 'Pllakat lëvizëse', 'Hip mbi pllakën lëvizëse dhe vëzhgo lëvizjen.', 'Pllaka dhe personazhi funksionojnë siç pritet.'),
    ('REG-06', 'Përplasja me pemët', 'Lëviz drejt pemëve të testuara.', 'Përplasja funksionon siç pritet.'),
    ('REG-07', 'Përplasja me murin', 'Lëviz drejt murit të testuar.', 'Përplasja funksionon siç pritet.'),
    ('REG-08', 'Retest i BUG-01: gurët', 'Përsërit përplasjen me disa gurë pas rregullimit.', 'Retest-i kalon; personazhi nuk futet brenda gurëve.'),
]
for row_idx, (check_id, behavior, steps, expected) in enumerate(regressions, 5):
    row = [check_id, 'BUG-01', behavior, 'Pa dhënë', steps, expected, expected + ' Sipas përdoruesit.', 'PASS', 'Sipas përdoruesit', source_note]
    for col_idx, value in enumerate(row, 1):
        ws.cell(row_idx, col_idx).value = value

# Gate reflects that a known collision defect remains open and evidence/build metadata are unavailable.
ws = wb['Alpha Gate']
gate_rows = {
    5: ('PASS', 'Build-i dhe testimet raportohen të ekzekutueshme nga përdoruesi; versioni nuk është dhënë.'),
    6: ('PASS', 'Funksionet e tjera raportohen se punojnë; pa verifikim të pavarur.'),
    7: ('PASS', 'BUG-01 u rregullua dhe retest-i kaloi sipas përdoruesit (TP-09).'),
    8: ('PASS', 'BUG-01 është regjistruar, prioritizuar dhe shënuar VERIFIED pas retest-it.'),
    9: ('PASS', 'Retest-i i gurëve dhe regression-et REG-01–REG-08 raportohen PASS.'),
}
for row_idx, (status, evidence) in gate_rows.items():
    ws.cell(row_idx, 3).value = status
    ws.cell(row_idx, 4).value = evidence
ws['D12'] = 'READY sipas rezultateve të raportuara: BUG-01 u rregullua dhe retest-i kaloi.'
ws['D14'] = 'Build/tag nuk është dhënë.'
ws['D15'] = 'Ruaj versionin/build-in dhe lidh evidencën e testimit kur të jetë e disponueshme.'

wb.save(path)
