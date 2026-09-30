
########## FUNC @ 0x12765886 ########## (GhidraScript)  

void FUN_12765886(undefined4 *param_1)

{
  undefined1 uVar1;
  int iVar2;
  undefined4 uStack_14;
  uint uStack_10;
  int iStack_c;
  undefined4 *puStack_8;
  
                    /* 0x25886  154   */
  if (*(int *)((int)param_1 + 0x2e) == 0) {
    puStack_8 = param_1;
    *(undefined4 *)((int)param_1 + 0x2e) = 1;
    iVar2 = func_0x12768804(param_1,0);
    if (iVar2 == 0) {
      if (param_1[1] == 0x501) {
        param_1[1] = 0;
      }
      *(undefined4 *)((int)param_1 + 0x2e) = 0;
    }
    else {
      *(undefined4 *)((int)param_1 + 0x2e) = 0;
      if (*(byte *)((int)param_1 + 0x23) < 0x20) {
        switch(*(undefined1 *)((int)param_1 + 0x23)) {
        case 2:
          func_0x12766b39(param_1);
          func_0x12765805(param_1);
          break;
        case 3:
          param_1[0x81b] = 0;
          SendMessageA(*param_1,0x400,0x502,1);
          break;
        case 4:
          uVar1 = func_0x12769141(param_1);
          *(undefined1 *)(param_1 + 9) = uVar1;
          iStack_c = 0;
          SendMessageA(*param_1,0x400,0x503,&uStack_14);
          if (iStack_c != 0) {
            return;
          }
        default:
          *(undefined4 *)((int)param_1 + 0x2a) = 1;
          break;
        case 5:
          SendMessageA(*param_1,0x400,0x502,3);
          break;
        case 6:
          func_0x1276891e(param_1);
          break;
        case 7:
          param_1[0x81b] = 0;
          SendMessageA(*param_1,0x400,0x502,2);
          break;
        case 8:
          func_0x12766c13(param_1);
          break;
        case 0xb:
          SendMessageA(*param_1,0x400,0x502,0);
          break;
        case 0x13:
          func_0x12766b86(param_1);
          break;
        case 0x14:
          iVar2 = func_0x12769af3(param_1);
          if (iVar2 == 3) {
            func_0x12765ea1(param_1,*(undefined1 *)((int)param_1 + 0x22));
          }
          else if (iVar2 == 4) {
            func_0x12765c76(param_1,0);
          }
          else if (iVar2 == 5) {
            func_0x12765c76(param_1,1);
          }
          break;
        case 0x16:
          func_0x1276994e(param_1);
          break;
        case 0x1c:
          uStack_10 = func_0x12769141(param_1);
          uStack_10 = uStack_10 & 0xff;
          uStack_14 = func_0x127692a1(param_1);
          SendMessageA(*param_1,0x400,0x504,&uStack_14);
        }
      }
      else if ((*(char *)((int)param_1 + 0x36) == *(char *)((int)param_1 + 0x22)) &&
              (((((*(char *)((int)param_1 + 0x23) == -0xb ||
                  (*(char *)((int)param_1 + 0x23) == -0x14)) ||
                 (*(char *)((int)param_1 + 0x23) == -0x10)) ||
                ((*(char *)((int)param_1 + 0x23) == -0x22 ||
                 (*(char *)((int)param_1 + 0x23) == -0x24)))) ||
               ((*(char *)((int)param_1 + 0x23) == -0x26 ||
                (*(char *)((int)param_1 + 0x23) == -0x29)))))) {
        if (param_1[0x824] == 0) {
          SendMessageA(*param_1,0x400,0x507,*(undefined1 *)((int)param_1 + 0x23));
        }
        else {
          (*(code *)param_1[0x824])(param_1);
        }
      }
      else if ((*(char *)((int)param_1 + 0x22) == '\x01') && (*(char *)((int)param_1 + 0x23) == '2')
              ) {
        SendMessageA(*param_1,0x400,0x50f,0);
      }
      else {
        *(undefined4 *)((int)param_1 + 0x2a) = 1;
      }
    }
  }
  return;
}

 (GhidraScript)  
INFO  REPORT: Save succeeded for processed file: /CCTN240C.DLL (HeadlessAnalyzer)  
