-- 기존 DB 에 정렬순번 / 약병 색 컬럼 추가 (2026-12-05)
-- 두 값은 적용일자 이력과 관계없이 코드 단위로 쓰이며, 저장 시 같은 코드의 모든 이력 행에 함께 저장된다.
ALTER TABLE `wb_bherbcd`
  ADD COLUMN `SortSeq`     int DEFAULT NULL         COMMENT '정렬순번 (코드 단위, 약속처방·수입집계표 정렬)' AFTER `Cnt`,
  ADD COLUMN `BottleColor` varchar(10) DEFAULT NULL COMMENT '약병 색 RED/ORANGE/YELLOW/GREEN/BLUE/PURPLE, NULL=기본색(회색) (코드 단위)' AFTER `SortSeq`;
