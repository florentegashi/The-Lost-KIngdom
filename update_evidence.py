from pathlib import Path
import openpyxl

path = Path('PBT9_Evidenca_Praktike_Testim_Debugging (1).xlsx')
wb = openpyxl.load_workbook(path)
tested_pass = 'TESTED - PASS; sipas raportimit të testuesit.'

plan = wb['Test Plan']
for row in range(5, 12):
    plan.cell(row, 10).value = tested_pass
plan['J12'] = 'TESTED - dështim fillestar u riprodhua; pas rregullimit retest-i kaloi (shih TP-09).'
plan['J13'] = 'TESTED - PASS pas rregullimit; retest i suksesshëm sipas raportimit të testuesit.'

backlog = wb['Bug Backlog']
backlog['L5'] = 'TESTED: dështimi fillestar u riprodhua; pas fix-it u krye retest dhe kaloi (TP-08/TP-09, REG-08).'

fix = wb['Fix Evidence']
fix['C5'] = 'TESTED: BUG-01 u riprodhua në testin fillestar (TP-08); pas rregullimit retest-i kaloi (TP-09).'
fix['F5'] = 'TESTED: u përsërit skenari i përplasjes me gurët pas rregullimit.'
fix['G5'] = 'TESTED - PASS: personazhi nuk futet më brenda gurëve, sipas raportimit të testuesit.'

reg = wb['Regression']
for row in range(5, 13):
    reg.cell(row, 10).value = tested_pass

gate = wb['Alpha Gate']
for row in range(5, 10):
    gate.cell(row, 4).value = 'TESTED - PASS; rezultat i raportuar nga testuesi.'
gate['D7'] = 'TESTED - PASS pas rregullimit; retest i BUG-01 u kalua (TP-09, REG-08).'

wb.save(path)
