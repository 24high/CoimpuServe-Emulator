
########## FUNC FUN_120177b0 @ 120177b0 ########## (GhidraScript)  

undefined4 __thiscall FUN_120177b0(int param_1,char *param_2,int param_3,int param_4)

{
  byte *pbVar1;
  undefined4 *puVar2;
  char cVar3;
  undefined2 uVar4;
  int iVar5;
  undefined4 uVar6;
  undefined2 extraout_var;
  int *piVar7;
  undefined4 *unaff_FS_OFFSET;
  undefined1 auStack_40 [4];
  int iStack_3c;
  int iStack_38;
  int iStack_34;
  undefined4 uStack_30;
  int iStack_2c;
  int iStack_28;
  undefined4 uStack_24;
  int iStack_20;
  int iStack_1c;
  int iStack_18;
  int iStack_14;
  undefined4 uStack_10;
  undefined *puStack_c;
  undefined4 uStack_8;
  
                    /* 0x177b0  2453   */
  uStack_10 = *unaff_FS_OFFSET;
  uStack_8 = 0xffffffff;
  puStack_c = &UNK_12017f96;
  *unaff_FS_OFFSET = &uStack_10;
  *(undefined4 *)(param_1 + 0x10) = 0;
  iStack_1c = 0;
  uStack_24 = 1;
  iStack_28 = 0;
  iStack_14 = param_1;
  iStack_20 = func_0x12072d04(*(undefined4 *)(param_1 + 0x14));
  if (iStack_20 == 0) {
    *(undefined4 *)(iStack_14 + 0xb8) = 0xc;
  }
  else {
    iStack_3c = 0;
    iStack_38 = 0;
    iStack_34 = 0;
    uStack_30 = 0;
    if (*(int *)(iStack_14 + 0x90) == 0) {
      if (((*(int *)(iStack_14 + 0xbc) != 0) && (param_3 < 0)) && (param_2 != (char *)0x0)) {
        iStack_3c = func_0x12072ed8(iStack_20,param_2);
        if (iStack_3c == 0) {
          uStack_24 = 0;
          goto LAB_12017f76;
        }
        iStack_18 = iStack_3c;
        (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x34))
                  (*(undefined4 *)(iStack_14 + 4),&iStack_3c);
        if (iStack_38 != 0) {
          if (iStack_34 == 0) {
            uVar6 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x38))
                              (*(undefined4 *)(iStack_14 + 4),iStack_18);
            func_0x12072cce(&iStack_18);
            uStack_24 = uVar6;
            goto LAB_12017f76;
          }
          iStack_28 = 1;
        }
        func_0x12072cce(&iStack_18);
      }
      if ((*(int **)(iStack_14 + 0xbc) != (int *)0x0) &&
         (iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x30))(*(undefined4 *)(iStack_14 + 4))
         , iVar5 == 0)) {
        uStack_24 = 1;
        goto LAB_12017f76;
      }
      if ((*(int *)(iStack_14 + 0x8c) != 0) || (iVar5 = func_0x12001090(0), iVar5 == 0)) {
        iVar5 = func_0x120262b0(0,1);
        if (iVar5 == 0) {
          *(undefined4 *)(iStack_14 + 0xb8) = 0xb;
          uStack_24 = 0;
          goto LAB_12017f76;
        }
        *(undefined4 *)(iStack_14 + 0x8c) = 0;
      }
      cVar3 = func_0x12072ecc(iStack_20);
      if ((cVar3 == '\x01') || (iVar5 = func_0x12021740(), iVar5 != 0)) {
        iStack_1c = func_0x12072ed2(iStack_20);
        if (iStack_1c == 0) {
          *(undefined4 *)(iStack_14 + 0xb8) = 0xc;
        }
        else {
          cVar3 = func_0x12072ecc(iStack_20);
          if ((cVar3 != '\x01') || (*(int *)(iStack_14 + 0x18) != 0)) {
LAB_12017b2c:
            if (param_4 != 0) {
              if (iStack_1c != 0) {
                func_0x12072eae(iStack_1c);
              }
              (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                        (*(undefined4 *)(iStack_14 + 4),1,param_2);
              puVar2 = *(undefined4 **)(*(int *)(iStack_14 + 0xc0) + 0x1c);
              if (puVar2 != (undefined4 *)0x0) {
                (**(code **)*puVar2)(1);
              }
              *(undefined4 *)(*(int *)(iStack_14 + 0xc0) + 0x1c) = 0;
              uStack_24 = 1;
              goto LAB_12017f76;
            }
            if ((param_2 != (char *)0x0) && (*param_2 != '\0')) {
              func_0x120730c4(param_2);
              uStack_8 = 1;
              iVar5 = func_0x12073a84(0x3a);
              if (iVar5 == -1) {
                func_0x120730a6(*(undefined4 *)(*(int *)(iStack_14 + 0x18) + 0xc));
                func_0x12073694(0x120932b8);
                func_0x12073694(param_2);
              }
              puVar2 = *(undefined4 **)(*(int *)(iStack_14 + 0xc0) + 0x1c);
              if (puVar2 != (undefined4 *)0x0) {
                (**(code **)*puVar2)(1);
              }
              iStack_2c = func_0x120728f0(0x14);
              uStack_8._0_1_ = 2;
              uVar6 = 0;
              if (iStack_2c != 0) {
                uVar6 = func_0x12007220(iStack_18,auStack_40);
              }
              uStack_8 = CONCAT31(uStack_8._1_3_,1);
              *(undefined4 *)(*(int *)(iStack_14 + 0xc0) + 0x1c) = uVar6;
              if (iStack_28 == 0) {
                if (param_3 < 0) {
                  uVar4 = func_0x12072eba(iStack_1c,iStack_18);
                }
                else {
                  uVar4 = func_0x12072ec0(iStack_1c,iStack_18,param_3);
                }
              }
              else {
                uVar4 = func_0x12072eb4(iStack_1c,iStack_18,uStack_30);
              }
              switch(uVar4) {
              case 2:
                iVar5 = func_0x1201b2b0(iStack_1c,iStack_18);
joined_r0x12017eef:
                if (iVar5 == 0) {
LAB_12017ef1:
                  uStack_8 = 0xffffffff;
                  func_0x12017fa0();
                  goto LAB_12017efd;
                }
                break;
              case 3:
                if ((*(int **)(iStack_14 + 0xbc) != (int *)0x0) &&
                   ((**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                              (*(undefined4 *)(iStack_14 + 4),1,iStack_18), iStack_28 != 0)) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x38))
                            (*(undefined4 *)(iStack_14 + 4),param_2);
                }
                break;
              case 4:
                if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                            (*(undefined4 *)(iStack_14 + 4),1,iStack_18);
                  if ((0 < param_3) || (iVar5 = iStack_18, *(int *)(iStack_14 + 0x10) != 0)) {
                    iVar5 = 0;
                  }
                  iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x48))
                                    (*(undefined4 *)(iStack_14 + 4),iVar5,iStack_1c);
                  goto joined_r0x12017eef;
                }
                break;
              case 5:
                if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                            (*(undefined4 *)(iStack_14 + 4),1,iStack_18);
                  if ((0 < param_3) || (iVar5 = iStack_18, *(int *)(iStack_14 + 0x10) != 0)) {
                    iVar5 = 0;
                  }
                  iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x50))
                                    (*(undefined4 *)(iStack_14 + 4),iVar5,iStack_1c + 9);
                  goto joined_r0x12017eef;
                }
                break;
              case 6:
                if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                            (*(undefined4 *)(iStack_14 + 4),1,iStack_18);
                  piVar7 = (int *)(iStack_1c + 0x2e);
                  iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x4c))
                                    (*(undefined4 *)(iStack_14 + 4),piVar7,iStack_18);
                  if (iVar5 == 0) {
                    puVar2 = *(undefined4 **)(*(int *)(iStack_14 + 0xc0) + 0x1c);
                    if (puVar2 != (undefined4 *)0x0) {
                      (**(code **)*puVar2)(1);
                    }
                    *(undefined4 *)(*(int *)(iStack_14 + 0xc0) + 0x1c) = 0;
                    *(undefined4 *)(iStack_14 + 0xb8) = 5;
                    uStack_24 = 0;
                  }
                  else {
                    iVar5 = *piVar7;
                    if (iVar5 != 0) {
                      iVar5 = FUN_120177b0(iVar5,0xffffffff,0);
                      goto joined_r0x12017eef;
                    }
                  }
                }
                break;
              case 7:
                if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                            (*(undefined4 *)(iStack_14 + 4),1,iStack_18);
                  if ((0 < param_3) || (iVar5 = iStack_18, *(int *)(iStack_14 + 0x10) != 0)) {
                    iVar5 = 0;
                  }
                  iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x54))
                                    (*(undefined4 *)(iStack_14 + 4),iVar5,iStack_1c + 0x3f);
                  goto joined_r0x12017eef;
                }
                break;
              default:
                if (*(int *)(iStack_14 + 0xc0) != 0) {
                  puVar2 = *(undefined4 **)(*(int *)(iStack_14 + 0xc0) + 0x1c);
                  if (puVar2 != (undefined4 *)0x0) {
                    (**(code **)*puVar2)(1);
                  }
                  *(undefined4 *)(*(int *)(iStack_14 + 0xc0) + 0x1c) = 0;
                }
                iVar5 = func_0x1204e880(iStack_20,param_2);
                if (iVar5 == 0) goto LAB_12017ef1;
                uStack_24 = 0;
                break;
              case 9:
                if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x24))
                            (*(undefined4 *)(iStack_14 + 4),1,iStack_18);
                  (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x58))
                            (*(undefined4 *)(iStack_14 + 4),iStack_1c + 0x55);
                }
              }
              uStack_8 = 0xffffffff;
              func_0x12017fa0();
            }
            func_0x120730a6(param_2);
            if (iStack_1c != 0) {
              func_0x12072eae(iStack_1c);
            }
            goto LAB_12017f76;
          }
          func_0x120730b8();
          uStack_8 = 0;
          uVar4 = 0;
          if (*(int **)(iStack_14 + 0xbc) != (int *)0x0) {
            uVar6 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0xb4))();
            func_0x120730a6(uVar6);
            uVar4 = extraout_var;
          }
          iVar5 = func_0x12072ec6(iStack_1c,CONCAT22(uVar4,*(undefined2 *)(iStack_14 + 0x7c)),
                                  iStack_18);
          *(int *)(iStack_14 + 0x18) = iVar5;
          if (iVar5 != 0) {
            func_0x120730a6(*(undefined4 *)(iVar5 + 0xc));
            func_0x12073694(0x120932b4);
            func_0x12026610();
            func_0x12026140(0);
          }
          if (((*(byte **)(iStack_14 + 0x18) == (byte *)0x0) ||
              ((**(byte **)(iStack_14 + 0x18) & 4) != 0)) &&
             (iVar5 = func_0x1204ecb0(iStack_1c), iVar5 == 0)) {
            uStack_8 = 0xffffffff;
            *(undefined4 *)(iStack_14 + 0xb8) = 0xb;
            func_0x12017b88();
          }
          else {
            if (*(int **)(iStack_14 + 0xbc) == (int *)0x0) {
LAB_12017b20:
              uStack_8 = 0xffffffff;
              func_0x12017b88();
              goto LAB_12017b2c;
            }
            pbVar1 = *(byte **)(iStack_14 + 0x18);
            if ((*pbVar1 & 1) != 0) {
              (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x1c))
                        (CONCAT22((short)((uint)pbVar1 >> 0x10),*(undefined2 *)(pbVar1 + 0x14)));
            }
            iVar5 = *(int *)(iStack_14 + 0x18);
            if (((*(byte *)(iVar5 + 1) & 2) == 0) ||
               (iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x40))
                                  (*(undefined4 *)(iStack_14 + 4),*(undefined2 *)(iVar5 + 0x24),
                                   *(undefined4 *)(iVar5 + 0x26)), iVar5 != 0)) {
              if (((**(byte **)(iStack_14 + 0x18) & 2) == 0) ||
                 (iVar5 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x3c))
                                    (*(undefined4 *)(iStack_14 + 4),*(byte **)(iStack_14 + 0x18)),
                 iVar5 != 0)) goto LAB_12017b20;
              uStack_8 = 0xffffffff;
              func_0x12017b88();
            }
            else {
              uStack_8 = 0xffffffff;
              func_0x12017b88();
            }
          }
        }
      }
      else {
        *(undefined4 *)(iStack_14 + 0xb8) = 0xc;
      }
    }
    else {
      if (param_4 == 0) {
        if (*(int **)(iStack_14 + 0xbc) == (int *)0x0) {
          uStack_24 = 0;
        }
        else {
          uStack_24 = (**(code **)(**(int **)(iStack_14 + 0xbc) + 0x98))
                                (*(undefined4 *)(iStack_14 + 4),*(undefined4 *)(iStack_14 + 0x20),
                                 param_2);
        }
        goto LAB_12017f76;
      }
      if (*(int *)(iStack_14 + 0x20) != 0) {
        uStack_24 = SendMessageA(*(int *)(iStack_14 + 0x20),0x10,0,0);
        goto LAB_12017f76;
      }
    }
  }
LAB_12017efd:
  func_0x1202be90();
  if (iStack_1c != 0) {
    func_0x12072eae(iStack_1c);
  }
  uStack_24 = 0;
LAB_12017f76:
  *unaff_FS_OFFSET = uStack_10;
  return uStack_24;
}

 (GhidraScript)  
INFO  REPORT: Save succeeded for processed file: /CS3COR.DLL (HeadlessAnalyzer)  
