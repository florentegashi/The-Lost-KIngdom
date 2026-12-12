from pathlib import Path
import openpyxl

path = Path('PBT9_Evidenca_Praktike_Testim_Debugging (1).xlsx')
wb = openpyxl.load_workbook(path)
ws = wb['Bug Backlog']
items = [
    ('OBS-01', 'Lëvizja e personazhit', 'Lëvizja', 'Personazhi në gjendje normale', 'Lëviz personazhin në drejtimet e testuara.', 'Lëvizja funksionon siç pritet.', 'Lëvizja u testua dhe funksionon siç pritet.'),
    ('OBS-02', 'Kërcimi', 'Kërcimi', 'Personazhi në sipërfaqe të ecshme', 'Shtyp komandën e kërcimit.', 'Personazhi kërcen dhe kthehet në lojë.', 'Kërcimi u testua dhe funksionon siç pritet.'),
    ('OBS-03', 'Mbledhja e kristaleve dhe pikëve', 'Kristalet / pikët', 'Kristale të mbledhshme të pranishme', 'Mblidh kristalet dhe kontrollo pikët.', 'Kristalet mblidhen dhe pikët përditësohen.', 'Mbledhja e kristaleve dhe pikët u testuan dhe funksionojnë siç pritet.'),
    ('OBS-04', 'Humbja e lojës', 'Gjendja e humbjes', 'Lojë aktive', 'Kryej kushtin e humbjes.', 'Gjendja e humbjes shfaqet siç pritet.', 'Testimi i humbjes u krye dhe funksionon siç pritet.'),
    ('OBS-05', 'Pllakat lëvizëse', 'Pllakat lëvizëse', 'Personazhi pranë pllakës lëvizëse', 'Hip mbi pllakë dhe vëzhgo lëvizjen.', 'Pllaka lëviz dhe personazhi sillet siç pritet.', 'Pllakat lëvizëse u testuan dhe funksionojnë siç pritet.'),
    ('OBS-06', 'Përplasja me pemët', 'Përplasjet / pemët', 'Personazhi pranë pemës', 'Lëviz personazhin drejt pemës.', 'Personazhi nuk kalon përmes pengesës.', 'Përplasja me pemët u testua dhe funksionon siç pritet.'),
    ('OBS-07', 'Përplasja me murin', 'Përplasjet / muri', 'Personazhi pranë murit', 'Lëviz personazhin drejt murit.', 'Personazhi ndalet te muri.', 'Përplasja me murin u testua dhe funksionon siç pritet.'),
    ('OBS-08', 'Retest pas rregullimit të përplasjes me gurët', 'Përplasjet / gurët', 'Rregullimi i BUG-01 është aplikuar', 'Përsërit testin fillestar me gurët.', 'Personazhi ndalet dhe nuk depërton brenda gurëve.', 'Retest-i pas rregullimit u testua dhe kaloi (TP-09 / REG-08).'),
]
for row, (issue_id, title, feature, initial, steps, expected, actual) in enumerate(items, 6):
    values = [issue_id, 'OBSERVATION', title, feature, 'Pa dhënë', initial, steps, expected, actual, 'LOW', 'P3', 'TESTED - PASS; sipas raportimit të testuesit.', 'Pa caktuar', 'VERIFIED', 'Sipas përdoruesit']
    for col, value in enumerate(values, 1):
        ws.cell(row, col).value = value

# Count successful retests from the retest result field, not the overall fix status.
wb['PANELI']['B8'] = '=COUNTIF(\'Fix Evidence\'!G5:G19,"PASS*")'
wb.calculation.fullCalcOnLoad = True
wb.calculation.forceFullCalc = True
wb.calculation.calcMode = 'auto'
wb.save(path)
