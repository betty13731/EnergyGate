<?php

class Zend_View_Helper_ShowInst extends Zend_View_Helper_Abstract
{
    public function showInst($num)
    {
        if ($num==0) { return "0";}
        return number_format($num,0,'.',' ');
    }
}