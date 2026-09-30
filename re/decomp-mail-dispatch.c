
########## FUNC FUN_12008a26 @ 12008a26 ########## (GhidraScript)  

/* WARNING: Globals starting with '_' overlap smaller symbols at the same address */

int FUN_12008a26(uint param_1,int param_2)

{
  byte bVar1;
  undefined4 *puVar2;
  undefined4 in_EAX;
  int iVar3;
  undefined4 uVar4;
  byte *pbVar5;
  int iVar6;
  byte *pbVar7;
  int *piVar8;
  undefined4 *unaff_FS_OFFSET;
  bool bVar9;
  bool bVar10;
  byte *pbStack_4c;
  byte *pbStack_38;
  undefined4 uStack_30;
  int iStack_2c;
  int *piStack_28;
  int *piStack_24;
  int iStack_20;
  int *piStack_1c;
  int *piStack_18;
  int iStack_14;
  undefined4 uStack_10;
  undefined *puStack_c;
  int iStack_8;
  
  iStack_8 = 0xffffffff;
  puStack_c = &UNK_12009162;
  *unaff_FS_OFFSET = &uStack_10;
  piStack_28 = (int *)0x0;
  uStack_10 = in_EAX;
  piStack_18 = (int *)func_0x12009180(param_1);
  iStack_20 = 0;
  if (piStack_18 == (int *)0x0) {
    iStack_20 = 4;
  }
  else if (*(int *)(iStack_14 + 0x18) == 0) {
    *(undefined4 *)(iStack_14 + 0x18) = 1;
    iVar6 = *piStack_18;
    (**(code **)(iVar6 + 0x14))(piStack_18[3]);
    piStack_1c = piStack_18 + 1;
    iVar3 = _mbsicmp(*piStack_1c,_EXT_120931cc);
    if (iVar3 == 0) {
      func_0x12001090(&piStack_1c);
      (**(code **)(**(int **)(*(int *)(iStack_14 + 0x14) + 0xbc) + 0xf8))();
      (**(code **)(iVar6 + 0x18))(piStack_18[3]);
    }
    else {
      iVar3 = _mbsicmp(*piStack_1c,_EXT_120931c8);
      if (iVar3 == 0) {
        if (*(int *)(iStack_14 + 0x1c) != 0) {
          piVar8 = (int *)func_0x120728f0(0x14);
          iStack_8 = 0;
          piStack_1c = piVar8;
          if (piVar8 == (int *)0x0) {
            piStack_28 = (int *)0x0;
          }
          else {
            iVar3 = *(int *)(iStack_14 + 0x1c);
            func_0x120730b2(iVar3 + 4);
            iStack_8._0_1_ = 1;
            piVar8[2] = *(int *)(iVar3 + 8);
            func_0x120730b2(iVar3 + 0xc);
            iStack_8 = CONCAT31(iStack_8._1_3_,2);
            func_0x120730b2(iVar3 + 0x10);
            *piVar8 = (int)&EXT_12075000;
            piStack_28 = piVar8;
          }
          iStack_8 = 0xffffffff;
        }
        iVar3 = func_0x12018130(piStack_18,0,0xffffffff,1);
        if (iVar3 == 0) {
          iStack_20 = 7;
        }
      }
      else {
        iVar3 = _mbsicmp(*piStack_1c,_EXT_120931c4);
        if (iVar3 == 0) {
          iVar3 = func_0x12001090(&piStack_1c);
          if (((iVar3 == 0) || (piStack_1c != (int *)0x0)) &&
             (iVar3 = func_0x12018130(piStack_18,0,0xffffffff,1), iVar3 == 0)) {
            iStack_20 = 7;
          }
        }
        else {
          func_0x12007220(*piStack_1c,&iStack_2c);
          iStack_8 = 4;
          if (iStack_2c == 0) {
            func_0x120730b8();
            iStack_8._0_1_ = 5;
            iStack_2c = func_0x120730ca(0x3ead);
            if (iStack_2c != 0) {
              func_0x120730b8();
              iStack_8._0_1_ = 6;
              func_0x12073424(&iStack_20,piStack_24,*piStack_1c);
              (**(code **)**(undefined4 **)(*(int *)(iStack_14 + 0x14) + 0xbc))(iStack_20);
              iStack_8._0_1_ = 5;
              func_0x12008d68();
            }
            iStack_20 = 7;
            iStack_8 = CONCAT31(iStack_8._1_3_,4);
            func_0x12008d70();
          }
          if (iStack_20 == 0) {
            func_0x120730c4(pbStack_4c);
            iStack_8 = CONCAT31(iStack_8._1_3_,7);
            iVar3 = func_0x12073652(0x12093390);
            if ((iVar3 != 0) && (iVar3 = func_0x12073652(0x12093398), iVar3 == -1)) {
              uVar4 = func_0x12072d04(*(undefined4 *)(*(int *)(iStack_14 + 0x14) + 0x14));
              piStack_24 = (int *)func_0x12072ed8(uVar4,*piStack_1c);
              func_0x120730a6(piStack_24);
              func_0x120730a6(piStack_24);
              func_0x12072cce(&piStack_24);
            }
            if ((*(int *)(iStack_14 + 0x1c) == 0) ||
               (iVar3 = _stricmp(*(undefined4 *)(*(int *)(iStack_14 + 0x1c) + 0xc),uStack_30),
               iVar3 == 0)) {
              bVar10 = false;
            }
            else {
              bVar10 = true;
            }
            puVar2 = *(undefined4 **)(iStack_14 + 0x1c);
            if (((puVar2 != (undefined4 *)0x0) &&
                (((bVar10 || (puVar2 == (undefined4 *)0x0)) || (-1 < piStack_18[2])))) ||
               (puVar2 == (undefined4 *)0x0)) {
              bVar10 = false;
              if (puVar2 != (undefined4 *)0x0) {
                piVar8 = (int *)func_0x120728f0(0x14);
                iStack_8._0_1_ = 9;
                piStack_24 = piVar8;
                if (piVar8 == (int *)0x0) {
                  piStack_28 = (int *)0x0;
                }
                else {
                  iVar3 = *(int *)(iStack_14 + 0x1c);
                  func_0x120730b2(iVar3 + 4);
                  iStack_8._0_1_ = 10;
                  piVar8[2] = *(int *)(iVar3 + 8);
                  func_0x120730b2(iVar3 + 0xc);
                  iStack_8._0_1_ = 0xb;
                  func_0x120730b2(iVar3 + 0x10);
                  *piVar8 = (int)&EXT_12075000;
                  piStack_28 = piVar8;
                }
                iStack_8 = CONCAT31(iStack_8._1_3_,7);
              }
              pbVar5 = (byte *)0x1209339c;
              do {
                bVar1 = *pbStack_4c;
                bVar9 = bVar1 < *pbVar5;
                if (bVar1 != *pbVar5) {
LAB_12008ec7:
                  iVar3 = (1 - (uint)bVar9) - (uint)(bVar9 != 0);
                  goto LAB_12008ecc;
                }
                if (bVar1 == 0) break;
                bVar1 = pbStack_4c[1];
                bVar9 = bVar1 < pbVar5[1];
                if (bVar1 != pbVar5[1]) goto LAB_12008ec7;
                pbStack_4c = pbStack_4c + 2;
                pbVar5 = pbVar5 + 2;
              } while (bVar1 != 0);
              iVar3 = 0;
LAB_12008ecc:
              if (((iVar3 == 0) && (*(char *)(*(int *)(iStack_14 + 0x14) + 0x9c) == '\x02')) &&
                 ((iVar3 = func_0x12001090(&piStack_24), iVar3 == 0 || (piStack_24 != (int *)0x0))))
              {
                bVar10 = true;
                piVar8 = *(int **)(*(int *)(iStack_14 + 0x14) + 0xbc);
                if (piVar8 != (int *)0x0) {
                  (**(code **)(*piVar8 + 0xf0))(piStack_18[3],1);
                }
                iVar3 = func_0x1204e2b0();
                if (iVar3 == 0) {
                  iStack_20 = 7;
                }
                piVar8 = *(int **)(*(int *)(iStack_14 + 0x14) + 0xbc);
                if (piVar8 != (int *)0x0) {
                  (**(code **)(*piVar8 + 0xf0))(piStack_18[3],0);
                }
              }
              if ((!bVar10) &&
                 (iVar3 = func_0x12018130(piStack_18,*piStack_1c,piStack_18[2],0), iVar3 == 0)) {
                iStack_20 = 7;
              }
            }
            else if (iStack_20 == 0) {
              if (puVar2 != (undefined4 *)0x0) {
                (**(code **)*puVar2)(1);
              }
              piStack_24 = (int *)func_0x120728f0(0x14);
              iStack_8._0_1_ = 8;
              uVar4 = 0;
              if (piStack_24 != (int *)0x0) {
                uVar4 = func_0x12007220(*piStack_1c,&iStack_2c);
              }
              iStack_8 = (uint)iStack_8._1_3_ << 8;
              *(undefined4 *)(iStack_14 + 0x1c) = uVar4;
            }
            iStack_8 = CONCAT31(iStack_8._1_3_,4);
            func_0x120090ca();
          }
          iStack_8 = 0xffffffff;
          func_0x1200916c();
        }
      }
    }
    (**(code **)(**(int **)(*(int *)(iStack_14 + 0x14) + 0xbc) + 0xf8))();
    if (iStack_20 == 0) {
      if (((*(int *)(iStack_14 + 0x1c) != 0) && (iVar3 = func_0x1200b0d0(), iVar3 != 0)) &&
         (iVar3 = (**(code **)(**(int **)(*(int *)(iStack_14 + 0x14) + 0xbc) + 0x2c))
                            (*(undefined4 *)(*(int *)(iStack_14 + 0x14) + 4),
                             *(undefined4 *)(iStack_14 + 0x1c)), iVar3 == 0)) {
        iStack_20 = 6;
      }
      if ((iStack_20 == 0) && (iVar3 = (**(code **)(iVar6 + 0x18))(piStack_18[3]), iVar3 == 0)) {
        iStack_20 = 6;
      }
    }
    (**(code **)(iVar6 + 0x1c))(piStack_18[3]);
    piVar8 = (int *)(param_1 & 0xffff);
    *(undefined4 *)(iStack_14 + 0x18) = 0;
    func_0x12073b92(piVar8,1);
    if ((param_2 != 0) && (piStack_18 != (int *)0x0)) {
      (**(code **)(iVar6 + 4))(1);
    }
    if (piStack_28 != (int *)0x0) {
      if ((*(int *)(*(int *)(iStack_14 + 0x14) + 0x3c) != 0) &&
         (piStack_18 = piVar8, (int)piVar8 < *(int *)(iStack_14 + 8))) {
        do {
          piVar8 = (int *)func_0x12009180(piStack_18);
          func_0x12007220(piVar8[1],&piStack_1c);
          iStack_8 = 0xd;
          if (piStack_1c != (int *)0x0) {
            pbVar5 = (byte *)piStack_28[3];
            pbVar7 = pbStack_38;
            do {
              bVar1 = *pbVar5;
              bVar10 = bVar1 < *pbVar7;
              if (bVar1 != *pbVar7) {
LAB_120090d2:
                iVar6 = (1 - (uint)bVar10) - (uint)(bVar10 != 0);
                goto LAB_120090d7;
              }
              if (bVar1 == 0) break;
              bVar1 = pbVar5[1];
              bVar10 = bVar1 < pbVar7[1];
              if (bVar1 != pbVar7[1]) goto LAB_120090d2;
              pbVar5 = pbVar5 + 2;
              pbVar7 = pbVar7 + 2;
            } while (bVar1 != 0);
            iVar6 = 0;
LAB_120090d7:
            if (iVar6 == 0) {
              func_0x12073b92(piStack_18,1);
              piStack_18 = (int *)((int)piStack_18 + -1);
              if (piVar8 != (int *)0x0) {
                (**(code **)(*piVar8 + 4))(1);
              }
            }
          }
          iStack_8 = 0xffffffff;
          func_0x1200915a();
          piStack_18 = (int *)((int)piStack_18 + 1);
        } while ((int)piStack_18 < *(int *)(iStack_14 + 8));
      }
      if (piStack_28 != (int *)0x0) {
        (**(code **)*piStack_28)(1);
      }
    }
    (**(code **)(**(int **)(*(int *)(iStack_14 + 0x14) + 0xbc) + 0x28))();
    (**(code **)(**(int **)(*(int *)(iStack_14 + 0x14) + 0xbc) + 0x100))();
  }
  else {
    iStack_20 = 3;
  }
  *unaff_FS_OFFSET = uStack_10;
  return iStack_20;
}

 (GhidraScript)  

########## FUNC FUN_1204e2b6 @ 1204e2b6 ########## (GhidraScript)  

int __fastcall FUN_1204e2b6(int *param_1)

{
  undefined4 *puVar1;
  undefined4 in_EAX;
  undefined4 uVar2;
  undefined4 *unaff_FS_OFFSET;
  undefined4 auStack_44 [5];
  undefined1 auStack_30 [4];
  int iStack_2c;
  int iStack_18;
  int iStack_14;
  undefined4 uStack_10;
  undefined *puStack_c;
  int iStack_8;
  
  iStack_8 = 0xffffffff;
  puStack_c = &UNK_1204e506;
  *unaff_FS_OFFSET = &uStack_10;
  uStack_10 = in_EAX;
  func_0x12004f00();
  iStack_8 = 0;
  func_0x12004f00();
  iStack_8._0_1_ = 1;
  if (param_1[5] == 0) {
    param_1[0x2e] = 10;
  }
  else {
    func_0x1200cab0(*(undefined4 *)(param_1[0x4d] + 4),param_1[0x12]);
    if (*(int *)(iStack_2c + -8) != 0) {
      if ((*(uint *)(param_1[0x4d] + 0x28) & 0x80000000) != 0) {
        func_0x1204fc30(auStack_44);
      }
      func_0x1204ec50();
      func_0x12072e72(param_1[5],0);
      func_0x1201b560(1,1);
      if ((int *)param_1[0x2f] != (int *)0x0) {
        (**(code **)(*(int *)param_1[0x2f] + 0xbc))(param_1[1],1);
      }
      iStack_18 = func_0x12072cf2(param_1[5],iStack_2c,*(undefined2 *)((int)param_1 + 0x6a),
                                  param_1[0x1d],param_1[0x14],auStack_44[0]);
      param_1[0x23] = iStack_18;
      param_1[0x22] = iStack_18;
      if ((int *)param_1[0x2f] != (int *)0x0) {
        (**(code **)(*(int *)param_1[0x2f] + 0xc0))(param_1[1],iStack_18,1);
      }
      func_0x1201b560(1,0);
      if (iStack_18 == 0) {
        iStack_14 = func_0x12072d16(param_1[5]);
        if ((iStack_14 != 0) && ((undefined4 *)param_1[0x2f] != (undefined4 *)0x0)) {
          (*(code *)**(undefined4 **)param_1[0x2f])(iStack_14);
          (**(code **)(*param_1 + 0x10))(iStack_14);
          func_0x12072cce(&iStack_14);
        }
        if (param_1[0x30] != 0) {
          puVar1 = *(undefined4 **)(param_1[0x30] + 0x1c);
          if (puVar1 != (undefined4 *)0x0) {
            (**(code **)*puVar1)(1);
          }
          *(undefined4 *)(param_1[0x30] + 0x1c) = 0;
        }
      }
      else {
        if (param_1[0x2f] != 0) {
          func_0x12021460(5);
          (**(code **)(*(int *)param_1[0x2f] + 0x10))(param_1[1]);
          (**(code **)(*(int *)param_1[0x2f] + 0x24))(param_1[1],2,0);
        }
        if (param_1[0x30] != 0) {
          puVar1 = *(undefined4 **)(param_1[0x30] + 0x1c);
          if (puVar1 != (undefined4 *)0x0) {
            (**(code **)*puVar1)(1);
          }
          iStack_14 = func_0x120728f0(0x14);
          iStack_8._0_1_ = 2;
          uVar2 = 0;
          if (iStack_14 != 0) {
            uVar2 = func_0x12007220(0x12093290,auStack_30);
          }
          *(undefined4 *)(param_1[0x30] + 0x1c) = uVar2;
        }
      }
      iStack_8 = (uint)iStack_8._1_3_ << 8;
      func_0x1204e4fe();
      iStack_8 = 0xffffffff;
      func_0x1204e510();
      goto LAB_1204e313;
    }
  }
  iStack_8 = (uint)iStack_8._1_3_ << 8;
  func_0x1204e4fe();
  iStack_8 = 0xffffffff;
  func_0x1204e510();
  iStack_18 = 0;
LAB_1204e313:
  *unaff_FS_OFFSET = uStack_10;
  return iStack_18;
}

 (GhidraScript)  

########## FUNC FUN_1204e056 @ 1204e056 ########## (GhidraScript)  

void __fastcall FUN_1204e056(undefined4 *param_1)

{
  undefined4 in_EAX;
  undefined4 *unaff_FS_OFFSET;
  undefined4 uStack_10;
  undefined *puStack_c;
  int iStack_8;
  
  puStack_c = &UNK_1204e1c0;
  *param_1 = &EXT_12078e08;
  *unaff_FS_OFFSET = &uStack_10;
  iStack_8 = 0xe;
  uStack_10 = in_EAX;
  func_0x1204e1e0(param_1);
  iStack_8._0_1_ = 0xd;
  func_0x1204e117();
  iStack_8._0_1_ = 0xc;
  func_0x1204e125();
  iStack_8._0_1_ = 0xb;
  func_0x1204e133();
  iStack_8._0_1_ = 10;
  func_0x1204e141();
  iStack_8._0_1_ = 9;
  func_0x1204e14f();
  iStack_8._0_1_ = 8;
  func_0x1204e15d();
  iStack_8._0_1_ = 7;
  func_0x1204e168();
  iStack_8._0_1_ = 6;
  func_0x1204e173();
  iStack_8._0_1_ = 5;
  func_0x1204e17e();
  iStack_8._0_1_ = 4;
  func_0x1204e189();
  iStack_8._0_1_ = 3;
  func_0x1204e194();
  iStack_8._0_1_ = 2;
  func_0x1204e19f();
  iStack_8._0_1_ = 1;
  func_0x1204e1aa();
  iStack_8 = (uint)iStack_8._1_3_ << 8;
  func_0x1204e1b5();
  iStack_8 = 0xffffffff;
  func_0x1204e1ca();
  *unaff_FS_OFFSET = uStack_10;
  return;
}

 (GhidraScript)  
INFO  REPORT: Save succeeded for processed file: /CS3COR.DLL (HeadlessAnalyzer)  
